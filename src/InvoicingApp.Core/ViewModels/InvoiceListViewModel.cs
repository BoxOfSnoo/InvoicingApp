using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class InvoiceListViewModel : ObservableObject
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IBusinessProfileRepository _profileRepository;
    private readonly ITaxRepository _taxRepository;

    public ObservableCollection<Invoice> Invoices { get; } = [];
    public ObservableCollection<Customer> Customers { get; } = [];
    public ObservableCollection<InvoiceLine> Lines { get; } = [];
    public Dictionary<int, string> CustomerNames { get; } = [];

    [ObservableProperty] public partial Invoice? SelectedInvoice { get; set; }
    [ObservableProperty] public partial Customer? SelectedCustomer { get; set; }
    [ObservableProperty] public partial string DateText { get; set; } = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string Notes { get; set; } = "";
    [ObservableProperty] public partial string? StatusMessage { get; set; }
    [ObservableProperty] public partial InvoiceTotals? Totals { get; set; }
    /// <summary>Parsed clipboard data awaiting the column-mapping picker; the view
    /// shows the picker dialog while this is set.</summary>
    [ObservableProperty] public partial ImportPreview? PendingPaste { get; set; }

    /// <summary>Editor is editable only while the selected invoice is a draft (or new).
    /// Finalized and paid invoices are immutable.</summary>
    public bool IsDraft => SelectedInvoice is null or { Status: InvoiceStatus.Draft };

    public bool CanReopen => SelectedInvoice is { Status: InvoiceStatus.Finalized };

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
        ITaxRepository taxRepository)
    {
        _invoiceRepository = invoiceRepository;
        _customerRepository = customerRepository;
        _profileRepository = profileRepository;
        _taxRepository = taxRepository;
        Load();
        SelectedInvoice = null;
    }

    private void Load()
    {
        Invoices.Clear();
        foreach (var invoice in _invoiceRepository.GetAll())
            Invoices.Add(invoice);
        LoadCustomers();
    }

    private void LoadCustomers()
    {
        Customers.Clear();
        CustomerNames.Clear();
        foreach (var customer in _customerRepository.GetAll())
            CustomerNames[customer.Id] = customer.Name;
        foreach (var customer in _customerRepository.GetAll(activeOnly: true))
            Customers.Add(customer);
    }

    /// <summary>Reloads the customer dropdown (customers may have been added on
    /// another page), keeping the currently selected customer selected.</summary>
    public void RefreshCustomers()
    {
        var selectedId = SelectedCustomer?.Id;
        LoadCustomers();
        if (selectedId is int id)
            SelectedCustomer = Customers.FirstOrDefault(c => c.Id == id)
                ?? _customerRepository.Get(id);
    }

    partial void OnSelectedInvoiceChanged(Invoice? value)
    {
        foreach (var line in Lines)
            line.PropertyChanged -= OnLineChanged;
        Lines.Clear();

        if (value is null)
        {
            // Customers may have changed on another page since startup.
            LoadCustomers();
            // Deselection switches the editor to new-draft mode.
            SelectedCustomer = null;
            DateText = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Notes = "";
            OnPropertyChanged(nameof(SelectedCustomer));
        }
        else
        {
            DateText = value.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Notes = value.Notes;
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
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(BusinessName));
        RecomputeTotals();
    }

    partial void OnSelectedCustomerChanged(Customer? value) => RecomputeTotals();

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_hierarchyBusy) return;
        RecomputeTotals();
    }

    private bool _hierarchyBusy;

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
                SelectedCustomer, _taxRepository.GetAll());
    }

    private bool TryGetDate(out DateOnly date)
    {
        if (DateOnly.TryParse(DateText, CultureInfo.InvariantCulture, out date))
            return true;
        StatusMessage = "Invoice date must be a valid date (e.g. 2026-11-27).";
        return false;
    }

    [RelayCommand]
    private void New() => SelectedInvoice = null;

    [RelayCommand]
    private void Save()
    {
        if (SelectedCustomer is null)
        {
            StatusMessage = "Choose a customer.";
            return;
        }

        if (!TryGetDate(out var date)) return;

        if (SelectedInvoice is { } invoice)
        {
            if (!IsDraft)
            {
                StatusMessage = "Finalized and paid invoices cannot be edited.";
                return;
            }

            invoice.CustomerId = SelectedCustomer.Id;
            invoice.InvoiceDate = date;
            invoice.Notes = Notes;
            try
            {
                _invoiceRepository.Update(invoice);
            }
            catch (InvalidOperationException ex)
            {
                StatusMessage = ex.Message;
                return;
            }

            StatusMessage = "Invoice saved.";
        }
        else
        {
            var draft = new Invoice
            {
                CustomerId = SelectedCustomer.Id,
                InvoiceDate = date,
                Notes = Notes,
                Lines = Lines.ToList(),
            };
            _invoiceRepository.Add(draft);
            StatusMessage = "Draft invoice created.";
            Load();
            SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == draft.Id);
            return;
        }

        Load();
        SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == invoice.Id);
    }

    [RelayCommand]
    private void AddLine()
    {
        if (!IsDraft) return;
        var line = new InvoiceLine { UnitPrice = SelectedCustomer?.HourlyRate ?? 0m };
        line.PropertyChanged += OnLineChanged;
        Lines.Add(line);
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

    [RelayCommand]
    private void RemoveLine(InvoiceLine line)
    {
        if (!IsDraft) return;
        line.PropertyChanged -= OnLineChanged;
        Lines.Remove(line);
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
    private void FinalizeInvoice()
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

        StatusMessage = $"Reopened as draft; number {released} was released.";
        ReloadAndReselect(invoice.Id);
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
    public string BusinessName => _profileRepository.Get().Name;

    /// <summary>Everything the on-screen view and both exporters render for the selected invoice.</summary>
    public InvoiceDocumentData? BuildDocumentData()
    {
        if (SelectedInvoice is not { } invoice) return null;
        if (_customerRepository.Get(invoice.CustomerId) is not { } customer) return null;
        return new InvoiceDocumentData(
            _profileRepository.Get(), customer, invoice,
            InvoiceTotalsCalculator.Calculate(invoice, customer, _taxRepository.GetAll()));
    }

    private void ReloadAndReselect(int id)
    {
        Load();
        SelectedInvoice = Invoices.FirstOrDefault(i => i.Id == id);
    }
}
