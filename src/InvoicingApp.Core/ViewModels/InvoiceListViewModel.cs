using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class InvoiceListViewModel : ObservableObject
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IBusinessProfileRepository _profileRepository;
    private readonly ITaxRepository _taxRepository;
    private readonly ISolidtimeConnector _solidtime;
    private readonly ISettingsRepository _settingsRepository;

    public ObservableCollection<Invoice> Invoices { get; } = [];
    public ObservableCollection<Customer> Customers { get; } = [];
    public ObservableCollection<InvoiceLine> Lines { get; } = [];
    public Dictionary<int, string> CustomerNames { get; } = [];

    [ObservableProperty] public partial Invoice? SelectedInvoice { get; set; }
    [ObservableProperty] public partial Customer? SelectedCustomer { get; set; }
    [ObservableProperty] public partial DateTime? InvoiceDate { get; set; } = DateTime.Today;
    [ObservableProperty] public partial string Notes { get; set; } = "";
    /// <summary>Editor field for the draft's invoice number; blank means "assign at finalize".
    /// Watermark shows <see cref="SuggestedNumber"/>, which is never submitted.</summary>
    [ObservableProperty] public partial string NumberText { get; set; } = "";
    /// <summary>Watermark hint: the number a blank draft's finalization would assign.</summary>
    [ObservableProperty] public partial string SuggestedNumber { get; set; } = "";
    [ObservableProperty] public partial string? StatusMessage { get; set; }
    /// <summary>Boxed note above the action buttons: one line per retired number — number,
    /// retirement date, and the solidtime tags left on the entries. Null while there is no history.</summary>
    [ObservableProperty] public partial string? HistoryNote { get; set; }

    public bool HasHistory => !string.IsNullOrEmpty(HistoryNote);

    partial void OnHistoryNoteChanged(string? value) => OnPropertyChanged(nameof(HasHistory));
    [ObservableProperty] public partial InvoiceTotals? Totals { get; set; }
    /// <summary>Parsed clipboard data awaiting the column-mapping picker; the view
    /// shows the picker dialog while this is set.</summary>
    [ObservableProperty] public partial ImportPreview? PendingPaste { get; set; }

    /// <summary>Editor is editable only while the selected invoice is a draft (or new).
    /// Finalized and paid invoices are immutable.</summary>
    public bool IsDraft => SelectedInvoice is null or { Status: InvoiceStatus.Draft };

    public bool CanReopen => SelectedInvoice is { Status: InvoiceStatus.Finalized };

    /// <summary>The tagging retry shows for a finalized invoice in API mode: database mode
    /// cannot tag (read-only), and drafts tag automatically on finalize.</summary>
    public bool CanTagEntries => SelectedInvoice is { Status: InvoiceStatus.Finalized }
        && SolidtimeDefaults.FromAppSettings(_settingsRepository.Get()).ConnectionMode == SolidtimeConnectionMode.Api;

    /// <summary>False while the editor holds an unsaved new draft; export, delete,
    /// finalize and mark-paid all need a persisted invoice.</summary>
    public bool IsSaved => SelectedInvoice is not null;

    /// <summary>Only a persisted draft can be finalized or deleted.</summary>
    public bool IsSavedDraft => SelectedInvoice is { Status: InvoiceStatus.Draft };

    public string StatusText => SelectedInvoice switch
    {
        null => "New draft",
        { Number: string number } => $"{SelectedInvoice.Status} — {number}",
        _ => SelectedInvoice.Status.ToString(),
    };

    public InvoiceListViewModel(
        IInvoiceRepository invoiceRepository,
        ICustomerRepository customerRepository,
        IBusinessProfileRepository profileRepository,
        ITaxRepository taxRepository,
        ISolidtimeConnector solidtime,
        ISettingsRepository settingsRepository)
    {
        _invoiceRepository = invoiceRepository;
        _customerRepository = customerRepository;
        _profileRepository = profileRepository;
        _taxRepository = taxRepository;
        _solidtime = solidtime;
        _settingsRepository = settingsRepository;
        Load();
        SelectedInvoice = null;
    }

    private void Load()
    {
        _taxes = _taxRepository.GetAll();
        _businessProfile = _profileRepository.Get();
        Invoices.Clear();
        foreach (var invoice in _invoiceRepository.GetAll())
            Invoices.Add(invoice);
        LoadCustomers();
    }

    private void LoadCustomers()
    {
        Customers.Clear();
        CustomerNames.Clear();
        var all = _customerRepository.GetAll();
        foreach (var customer in all)
            CustomerNames[customer.Id] = customer.Name;
        // Active subset filtered in memory — one query instead of two.
        foreach (var customer in all.Where(c => c.IsActive))
            Customers.Add(customer);
    }

    /// <summary>Reloads the customer dropdown (customers may have been added on
    /// another page), keeping the currently selected customer selected.</summary>
    public void RefreshCustomers()
    {
        // Re-resolving the selection must not read as a user edit.
        _loadingEditor = true;
        try
        {
            var selectedId = SelectedCustomer?.Id;
            LoadCustomers();
            if (selectedId is int id)
                SelectedCustomer = Customers.FirstOrDefault(c => c.Id == id)
                    ?? _customerRepository.Get(id);
        }
        finally { _loadingEditor = false; }
    }

    partial void OnSelectedInvoiceChanged(Invoice? value)
    {
        _loadingEditor = true;
        try
        {
            // Editor load refreshes the tax/profile cache. The ctor's SelectedInvoice = null
            // is skipped by the property's equality check, so Load() primes them at startup.
            _taxes = _taxRepository.GetAll();
            _businessProfile = _profileRepository.Get();
            foreach (var line in Lines)
                line.PropertyChanged -= OnLineChanged;
            Lines.Clear();

            if (value is null)
            {
                // Customers may have changed on another page since startup.
                LoadCustomers();
                // Deselection switches the editor to new-draft mode.
                SelectedCustomer = null;
                InvoiceDate = DateTime.Today;
                Notes = "";
                NumberText = "";
                HistoryNote = null;
                OnPropertyChanged(nameof(SelectedCustomer));
            }
            else
            {
                InvoiceDate = value.InvoiceDate.ToDateTime(TimeOnly.MinValue);
                Notes = value.Notes;
                NumberText = value.Number?.Trim() ?? "";
                LoadHistory(value);
                // Populate the editor lines BEFORE LoadCustomers/SelectedCustomer: both reset
                // SelectedCustomer, which recomputes totals and syncs the draft's lines from the
                // editor collection. Syncing before population would swap in the previously
                // selected draft's lines (LoadCustomers clears the ComboBox, whose binding
                // pushes null here — same hazard the SelectedCustomer assignment has).
                foreach (var line in value.Lines)
                {
                    Lines.Add(line);
                    line.PropertyChanged += OnLineChanged;
                }
                LoadCustomers();
                // Drafts may reference a deactivated customer: fall back to the full lookup so
                // the editor still resolves, saves and previews that customer's taxes.
                SelectedCustomer = Customers.FirstOrDefault(c => c.Id == value.CustomerId)
                    ?? _customerRepository.Get(value.CustomerId);
            }

            OnPropertyChanged(nameof(IsDraft));
            OnPropertyChanged(nameof(IsSaved));
            OnPropertyChanged(nameof(IsSavedDraft));
            OnPropertyChanged(nameof(CanReopen));
            OnPropertyChanged(nameof(CanTagEntries));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(BusinessName));
            SuggestedNumber = IsDraft ? _invoiceRepository.SuggestedInvoiceNumber() : "";
            RecomputeTotals();
        }
        finally
        {
            _loadingEditor = false;
            _dirty = false;
        }
    }

    partial void OnSelectedCustomerChanged(Customer? value)
    {
        if (!_loadingEditor) _dirty = true;
        RecomputeTotals();
    }

    partial void OnNumberTextChanged(string value)
    {
        if (!_loadingEditor) _dirty = true;
    }

    partial void OnNotesChanged(string value)
    {
        if (!_loadingEditor) _dirty = true;
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_hierarchyBusy) return;
        _dirty = true;
        RecomputeTotals();
    }

    private bool _hierarchyBusy;

    /// <summary>Suppresses dirty tracking while the editor loads an invoice's fields.</summary>
    private bool _loadingEditor;
    private bool _dirty;

    /// <summary>Taxes and business profile cached at editor load instead of re-read per
    /// keystroke. Taxes/profile edited on another page apply on the next invoice selection
    /// or save; single-user app, so no invalidation is needed.</summary>
    private IReadOnlyList<TaxDefinition> _taxes = [];
    private BusinessProfile _businessProfile = new() { Name = "" };

    /// <summary>The editor holds unsaved edits; views prompt Save/Discard/Cancel before
    /// leaving (selection, module switch, app close). Cleared on load and on save.</summary>
    public bool IsDirty => _dirty;

    private void RecomputeTotals()
    {
        // Rolled-up values on summary lines change as children are edited; guard so the
        // property notifications raised by the roll-up itself do not re-enter.
        _hierarchyBusy = true;
        InvoiceLineHierarchy.Apply(Lines);
        _hierarchyBusy = false;
        // Drafts are edited through the Lines collection; keep the invoice object in sync so
        // both the live totals and Save persist exactly what the editor shows.
        if (SelectedInvoice is { Status: InvoiceStatus.Draft } draft)
            draft.Lines = Lines.ToList();
        // Snapshot rows win for finalized invoices; drafts recompute from the customer's taxes.
        Totals = SelectedInvoice is null && SelectedCustomer is null
            ? null
            : InvoiceTotalsCalculator.Calculate(
                SelectedInvoice ?? new Invoice { Lines = Lines.ToList() },
                SelectedCustomer, _taxes);
    }

    private DateOnly TryGetDate() => DateOnly.FromDateTime(InvoiceDate ?? DateTime.Today);

    // The picker can be cleared; an undated invoice falls back to today instead.
    partial void OnInvoiceDateChanged(DateTime? value)
    {
        if (value is null)
        {
            InvoiceDate = DateTime.Today;
            return;
        }
        if (!_loadingEditor) _dirty = true;
    }

    [RelayCommand]
    private void New() => SelectedInvoice = null;

    /// <summary>Persists the editor; false = validation or repository refusal
    /// (StatusMessage says why), true = saved and editor state clean.</summary>
    public bool TrySave()
    {
        if (SelectedCustomer is null)
        {
            StatusMessage = "Choose a customer.";
            return false;
        }

        var date = TryGetDate();
        // Same padding Finalize applies, so drafts store what the user sees in the field.
        var number = string.IsNullOrWhiteSpace(NumberText) ? null : NumberText.Trim().PadLeft(5, '0');
        NumberText = number ?? "";

        if (SelectedInvoice is { } invoice)
        {
            if (!IsDraft)
            {
                StatusMessage = "Finalized and paid invoices cannot be edited.";
                return false;
            }

            invoice.CustomerId = SelectedCustomer.Id;
            invoice.InvoiceDate = date;
            invoice.Notes = Notes;
            invoice.Number = number;
            try
            {
                _invoiceRepository.Update(invoice);
            }
            catch (InvalidOperationException ex)
            {
                StatusMessage = ex.Message;
                return false;
            }

            _dirty = false;
            StatusMessage = "Invoice saved.";
            Load();
            SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == invoice.Id);
            return true;
        }
        else
        {
            var draft = new Invoice
            {
                CustomerId = SelectedCustomer.Id,
                InvoiceDate = date,
                Notes = Notes,
                Number = number,
                Lines = Lines.ToList(),
            };
            _invoiceRepository.Add(draft);
            _dirty = false;
            StatusMessage = "Draft invoice created.";
            Load();
            SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == draft.Id);
            return true;
        }
    }

    [RelayCommand]
    private void Save() => TrySave();

    [RelayCommand]
    private void AddLine()
    {
        if (!IsDraft) return;
        var line = new InvoiceLine { UnitPrice = SelectedCustomer?.HourlyRate ?? 0m };
        line.PropertyChanged += OnLineChanged;
        Lines.Add(line);
        _dirty = true;
        RecomputeTotals();
    }

    /// <summary>Comment line: shows on the invoice but carries no amounts and never affects totals.</summary>
    [RelayCommand]
    private void AddNote()
    {
        if (!IsDraft) return;
        var line = new InvoiceLine { Kind = LineKind.Note };
        line.PropertyChanged += OnLineChanged;
        Lines.Add(line);
        _dirty = true;
        RecomputeTotals();
    }

    /// <summary>Running-subtotal display line with an overline; never affects the invoice totals.</summary>
    [RelayCommand]
    private void AddSubtotal()
    {
        if (!IsDraft) return;
        var line = new InvoiceLine { Kind = LineKind.Subtotal, Description = "Subtotal" };
        line.PropertyChanged += OnLineChanged;
        Lines.Add(line);
        _dirty = true;
        RecomputeTotals();
    }

    /// <summary>Demotes the line one level (→ button); never deeper than under the line above it.
    /// An empty line demoted under a quantity-holding non-summary line receives that quantity
    /// (the child owns the quantity; the parent keeps only its rate).</summary>
    [RelayCommand]
    private void DemoteLine(InvoiceLine line)
    {
        if (!IsDraft) return;
        var index = Lines.IndexOf(line);
        if (index <= 0) return;
        var parent = Lines[index - 1];
        var max = parent.Level + 1;
        // Only normal lines can own children: demoting under a note or subtotal would
        // silently drop the line's amount from the invoice.
        if (parent.Kind != LineKind.Normal) return;
        if (line.Level >= max) return;
        // Transfer before the level change: setting Level raises PropertyChanged, which
        // recomputes the hierarchy and would flip the parent to IsSummary first.
        if (line.Quantity == 0 && parent.Quantity > 0 && !parent.IsSummary)
        {
            line.Quantity = parent.Quantity;
            parent.Quantity = 0;
        }
        line.Level = Math.Min(line.Level + 1, max);
        RecomputeTotals();
    }

    /// <summary>Promotes the line one level up (← button). Children stay put.</summary>
    [RelayCommand]
    private void PromoteLine(InvoiceLine line)
    {
        if (!IsDraft || line.Level == 0) return;
        line.Level--;
        RecomputeTotals();
    }

    /// <summary>Drag hover: shows the drop indicator for <paramref name="dragged"/> at insertion point
    /// <paramref name="index"/> (0..Count, Count = past the last line). Clears every row first; flags nothing
    /// while the drop would land inside the dragged line's own group — a no-op drop shows no target.</summary>
    public void PreviewDrop(InvoiceLine dragged, int index)
    {
        ClearDropIndicators();
        if (!IsDraft || Lines.Count == 0) return;
        index = Math.Clamp(index, 0, Lines.Count);
        var (start, end, eff) = GroupSpan(dragged);
        if (start < 0 || (index >= start && index <= end + 1)) return;
        var level = DropLevel(index, eff);
        var flagged = index < Lines.Count ? Lines[index] : Lines[^1];
        if (index < Lines.Count) flagged.IsDropBefore = true; else flagged.IsDropAfter = true;
        flagged.DropPreviewIndent = InvoiceLine.IndentFor(level);
    }

    /// <summary>Drag ended without a drop: clears every row's drop indicator.</summary>
    public void CancelDrop() => ClearDropIndicators();

    private void ClearDropIndicators()
    {
        foreach (var line in Lines)
        {
            line.IsDropBefore = false;
            line.IsDropAfter = false;
        }
    }

    /// <summary>Moves <paramref name="line"/> — with its children, when it is a summary — to insertion
    /// point <paramref name="index"/> at the level the preview showed, then recomputes summaries and totals.
    /// No-op outside drafts, and for drops into the line's own group or its current position.</summary>
    public void MoveLine(InvoiceLine line, int index)
    {
        ClearDropIndicators();
        if (!IsDraft || Lines.Count == 0) return;
        var (start, end, eff) = GroupSpan(line);
        if (start < 0) return;
        index = Math.Clamp(index, 0, Lines.Count);
        if (index >= start && index <= end + 1) return;

        var level = DropLevel(index, eff);

        var block = new List<InvoiceLine>(end - start + 1);
        for (var i = start; i <= end; i++) block.Add(Lines[i]);
        for (var i = end; i >= start; i--) Lines.RemoveAt(i);
        // Insertion points above the block keep their index; below it, the removed block shifts the target.
        var insert = index > end ? index - block.Count : index;
        for (var i = 0; i < block.Count; i++)
            block[i].Level = eff[start + i] + (level - eff[start]); // children keep their relative depth
        for (var i = 0; i < block.Count; i++) Lines.Insert(insert + i, block[i]);
        _dirty = true;
        RecomputeTotals();
    }

    /// <summary>The dragged line plus its contiguous deeper children: index span and the list's normalized levels.</summary>
    private (int Start, int End, int[] Eff) GroupSpan(InvoiceLine line)
    {
        var eff = InvoiceLineHierarchy.EffectiveLevels(Lines);
        var start = Lines.IndexOf(line);
        var end = start;
        if (start >= 0)
            while (end + 1 < Lines.Count && eff[end + 1] > eff[start]) end++;
        return (start, end, eff);
    }

    /// <summary>Level a line dropped at insertion point <paramref name="index"/> lands at: the level of the
    /// line below it, or the last line's level at the end of the list. Never a child of a note or subtotal —
    /// only normal lines own children (same rule as demote).</summary>
    private int DropLevel(int index, int[] eff)
    {
        var level = index < Lines.Count ? eff[index] : eff[Lines.Count - 1];
        if (index > 0 && Lines[index - 1].Kind != LineKind.Normal && level > eff[index - 1])
            level = eff[index - 1];
        return level;
    }

    [RelayCommand]
    private void RemoveLine(InvoiceLine line)
    {
        if (!IsDraft) return;
        line.PropertyChanged -= OnLineChanged;
        Lines.Remove(line);
        _dirty = true;
        RecomputeTotals();
    }

    /// <summary>Lines confirmed in the import dialog; the user still saves to persist them.</summary>
    public void AddImportedLines(IReadOnlyList<InvoiceLine> imported)
    {
        if (!IsDraft || imported.Count == 0) return;
        foreach (var line in imported)
        {
            line.PropertyChanged += OnLineChanged;
            Lines.Add(line);
        }

        _dirty = true;
        RecomputeTotals();
        StatusMessage = $"Imported {imported.Count} lines. Save the invoice to persist them.";
    }

    public void SetStatus(string message) => StatusMessage = message;

    /// <summary>Reads clipboard text supplied by the view and appends detail lines.
    /// Positional data imports directly; unexpected layouts open the mapping picker.</summary>
    [RelayCommand]
    private void PasteLines(string? text)
    {
        if (!IsDraft)
        {
            StatusMessage = "Pasting requires a draft.";
            return;
        }
        if (string.IsNullOrWhiteSpace(text))
        {
            StatusMessage = "Clipboard is empty.";
            return;
        }

        var preview = ClipboardParser.Read(text);
        if (preview.Rows.Count == 0)
        {
            StatusMessage = "Clipboard has no rows to paste.";
            return;
        }

        if (ClipboardParser.FitsPositional(preview))
        {
            ImportPaste(preview, PasteMapping.Positional(preview.Headers.Count));
            return;
        }

        PendingPaste = preview;
    }

    /// <summary>Mapping confirmed in the picker dialog.</summary>
    public void ConfirmPasteMapping(PasteMapping mapping)
    {
        if (PendingPaste is not { } preview) return;
        PendingPaste = null;
        ImportPaste(preview, mapping);
    }

    /// <summary>Picker dismissed; nothing is imported.</summary>
    public void CancelPaste() => PendingPaste = null;

    private void ImportPaste(ImportPreview preview, PasteMapping mapping)
    {
        var (lines, errors) = PasteImporter.Import(preview, mapping);
        var skipped = preview.Rows.Count - lines.Count;
        AddImportedLines(lines);
        StatusMessage = lines.Count > 0
            ? $"Pasted {lines.Count} lines, skipped {skipped} rows. Save the invoice to persist them."
            : $"Pasted 0 lines. {errors.FirstOrDefault() ?? "No rows produced a line."}";
    }

    [RelayCommand]
    private async Task FinalizeInvoice()
    {
        if (SelectedInvoice is not { Status: InvoiceStatus.Draft } invoice)
        {
            StatusMessage = "Only draft invoices can be finalized.";
            return;
        }

        if (string.IsNullOrWhiteSpace(_profileRepository.Get().Name))
        {
            StatusMessage = "Complete the business profile before finalizing.";
            return;
        }

        string number;
        try
        {
            number = _invoiceRepository.Finalize(invoice.Id);
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        StatusMessage = $"Finalized as {number}.";
        ReloadAndReselect(invoice.Id);

        // Tag solidtime entries after the finalize commit; a tagging failure leaves the
        // invoice finalized and the retry action available.
        if (SelectedInvoice is { } finalized)
        {
            var (succeeded, message) = await TagSolidtimeEntriesAsync(finalized);
            if (message is not null)
                StatusMessage = succeeded ? message : $"Finalized as {number}. {message}";
        }
    }

    /// <summary>Tags the invoice's solidtime entries (API mode only) with "invoiced", the
    /// assigned invoice number, and the invoice year. Returns the status message (null when
    /// there is nothing to tag: no mapped entries, or database mode) and whether it succeeded.
    /// A failure here never undoes the finalize.</summary>
    private async Task<(bool Succeeded, string? Message)> TagSolidtimeEntriesAsync(Invoice invoice)
    {
        var entryIds = invoice.Lines.Select(l => l.SolidtimeEntryId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct()
            .ToList();
        if (entryIds.Count == 0) return (true, null);

        var settings = SolidtimeDefaults.FromAppSettings(_settingsRepository.Get());
        if (settings.ConnectionMode != SolidtimeConnectionMode.Api) return (true, null);

        var tags = new[] { "invoiced", invoice.Number ?? "", invoice.InvoiceDate.Year.ToString(CultureInfo.InvariantCulture) }
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .ToList();
        try
        {
            await Task.Run(() => _solidtime.TagEntries(settings, entryIds, tags));
            return (true, $"Tagged {entryIds.Count} solidtime {(entryIds.Count == 1 ? "entry" : "entries")}.");
        }
        catch (Exception ex)
        {
            return (false, $"Tagging solidtime failed: {ex.Message}");
        }
    }

    /// <summary>Re-runs solidtime tagging for a finalized invoice after a failed automatic
    /// pass. Tagging merges, so a second run changes nothing.</summary>
    [RelayCommand]
    private async Task TagEntries()
    {
        if (SelectedInvoice is not { Status: InvoiceStatus.Finalized } invoice) return;
        var (_, message) = await TagSolidtimeEntriesAsync(invoice);
        StatusMessage = message ?? "No solidtime entries to tag.";
    }

    [RelayCommand]
    private void MarkPaid()
    {
        if (SelectedInvoice is not { } invoice) return;
        try
        {
            _invoiceRepository.MarkPaid(invoice.Id, DateOnly.FromDateTime(DateTime.Today));
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        StatusMessage = "Invoice marked as paid.";
        ReloadAndReselect(invoice.Id);
    }

    [RelayCommand]
    private void ReopenInvoice()
    {
        if (SelectedInvoice is not { Status: InvoiceStatus.Finalized } invoice)
        {
            StatusMessage = "Only finalized invoices can be reopened.";
            return;
        }

        var released = invoice.Number ?? "";
        try
        {
            _invoiceRepository.Reopen(invoice.Id);
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        StatusMessage = $"Reopened as draft; old number {released} is retired into this invoice's history.";
        ReloadAndReselect(invoice.Id);
        // Reopening is the one action that changes history; refresh it even when the
        // reselection hands back the same invoice instance (no change notification).
        LoadHistory(invoice);
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedInvoice is not { } invoice) return;
        try
        {
            _invoiceRepository.Delete(invoice.Id);
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
            return;
        }

        StatusMessage = "Draft invoice deleted.";
        Load();
        SelectedInvoice = null;
    }

    /// <summary>Business name shown on the on-screen invoice rendering.</summary>
    public string BusinessName => _businessProfile.Name;

    /// <summary>Everything the on-screen view and both exporters render for the selected invoice.</summary>
    public InvoiceDocumentData? BuildDocumentData()
    {
        if (SelectedInvoice is not { } invoice) return null;
        if (_customerRepository.Get(invoice.CustomerId) is not { } customer) return null;
        var taxes = _taxRepository.GetAll();
        return new InvoiceDocumentData(
            _profileRepository.Get(), customer, invoice,
            InvoiceTotalsCalculator.Calculate(invoice, customer, taxes), taxes);
    }

    /// <summary>Default save-dialog filename for PDF/Excel export: drafts carry the Invoice prefix
    /// (no space) and -draft suffix around their stored number (or the watermark's suggested number
    /// when blank); finalized and paid invoices keep their number, prefixed when it is still bare.</summary>
    public string SuggestedExportFileName(string extension)
    {
        if (SelectedInvoice is not { } invoice) return "";
        var name = invoice.Status == InvoiceStatus.Draft
            ? $"Invoice{(string.IsNullOrWhiteSpace(invoice.Number) ? _invoiceRepository.SuggestedInvoiceNumber() : invoice.Number)}-draft"
            : invoice.Number is { Length: > 0 } n && !n.StartsWith("Invoice", StringComparison.Ordinal)
                ? $"Invoice{n}"
                : invoice.Number ?? "";
        return $"{name}.{extension}";
    }

    private void LoadHistory(Invoice invoice)
    {
        var history = _invoiceRepository.GetHistory(invoice.Id);
        // Tag info reflects what API-mode finalization applies; direct/database mode never
        // tags (spec: no tagging attempted), so hide it there as well as for invoices
        // without solidtime references.
        var showTags = SolidtimeDefaults.FromAppSettings(_settingsRepository.Get()).ConnectionMode == SolidtimeConnectionMode.Api
            && invoice.Lines.Any(l => l.SolidtimeEntryId is { Length: > 0 });
        HistoryNote = history.Count == 0
            ? null
            : string.Join("\n", history.Select(h => showTags && h.Tags != ""
                ? $"{h.Number} retired {h.RetiredAt:yyyy-MM-dd} — tags: {h.Tags.Replace(",", ", ")}"
                : $"{h.Number} retired {h.RetiredAt:yyyy-MM-dd}"));
    }

    private void ReloadAndReselect(int id)
    {
        Load();
        SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == id);
    }
}
