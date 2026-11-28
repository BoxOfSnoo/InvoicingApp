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

    [ObservableProperty] private Invoice? _selectedInvoice;
    [ObservableProperty] private Customer? _selectedCustomer;
    [ObservableProperty] private string _dateText = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] private string _notes = "";
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private InvoiceTotals? _totals;

    /// <summary>Editor is editable only while the selected invoice is a draft (or new).
    /// Finalized and paid invoices are immutable.</summary>
    public bool IsDraft => SelectedInvoice is null or { Status: InvoiceStatus.Draft };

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

    partial void OnSelectedInvoiceChanged(Invoice? value)
    {
        // Customers may have changed on another page since startup.
        LoadCustomers();
        foreach (var line in Lines)
            line.PropertyChanged -= OnLineChanged;
        Lines.Clear();

        if (value is null)
        {
            // Deselection switches the editor to new-draft mode.
            _selectedCustomer = null;
            DateText = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Notes = "";
            OnPropertyChanged(nameof(SelectedCustomer));
        }
        else
        {
            SelectedCustomer = Customers.FirstOrDefault(c => c.Id == value.CustomerId);
            DateText = value.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Notes = value.Notes;
            foreach (var line in value.Lines)
            {
                Lines.Add(line);
                line.PropertyChanged += OnLineChanged;
            }
        }
        OnPropertyChanged(nameof(IsDraft));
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

    [RelayCommand]
    private void AddSummaryLine()
    {
        if (!IsDraft) return;
        var line = new InvoiceLine { Description = "Summary" };
        line.PropertyChanged += OnLineChanged;
        Lines.Add(line);
        RecomputeTotals();
    }

    /// <summary>Demotes the line under the line above it (→ button).</summary>
    [RelayCommand]
    private void DemoteLine(InvoiceLine line)
    {
        if (!IsDraft) return;
        var index = Lines.IndexOf(line);
        if (index <= 0) return;
        line.Level = Lines[index - 1].Level + 1;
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
