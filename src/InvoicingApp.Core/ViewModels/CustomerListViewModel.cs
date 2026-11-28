using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class TaxCheckItem : ObservableObject
{
    public TaxDefinition Tax { get; }
    public string Label => $"{Tax.Name} ({(Tax.Rate * 100).ToString("0.###", CultureInfo.InvariantCulture)}%)";
    [ObservableProperty] private bool _isChecked;

    public TaxCheckItem(TaxDefinition tax, bool isChecked)
    {
        Tax = tax;
        _isChecked = isChecked;
    }
}

public partial class CustomerListViewModel : ObservableObject
{
    private readonly ICustomerRepository _repository;
    private readonly ITaxRepository _taxRepository;
    private readonly IBusinessProfileRepository _profileRepository;

    public ObservableCollection<Customer> Customers { get; } = [];
    public ObservableCollection<TaxCheckItem> TaxChecks { get; } = [];

    [ObservableProperty] private Customer? _selectedCustomer;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _hourlyRate = "";
    [ObservableProperty] private string _paymentTerms = "Due on receipt";
    [ObservableProperty] private string _province = "";
    [ObservableProperty] private bool _isActive = true;
    [ObservableProperty] private string? _statusMessage;

    /// <summary>Payment terms options maintained in the business profile; the first is the default.</summary>
    public IReadOnlyList<string> PaymentTermsOptions =>
        // shortcut: snapshot per read; profile edits elsewhere show up on the next selection change
        _profileRepository.Get().PaymentTermsList is { Count: > 0 } list ? list : ["Due on receipt"];

    private bool _loadingCustomer;

    public CustomerListViewModel(ICustomerRepository repository, ITaxRepository taxRepository, IBusinessProfileRepository profileRepository)
    {
        _repository = repository;
        _taxRepository = taxRepository;
        _profileRepository = profileRepository;
        Load();
        LoadTaxChecks();
    }

    private void Load()
    {
        Customers.Clear();
        foreach (var c in _repository.GetAll())
            Customers.Add(c);
    }

    private void LoadTaxChecks()
    {
        TaxChecks.Clear();
        foreach (var tax in _taxRepository.GetAll())
            TaxChecks.Add(new TaxCheckItem(tax, isChecked: false));
    }

    partial void OnSelectedCustomerChanged(Customer? value)
    {
        _loadingCustomer = true;
        if (value is null)
        {
            // Deselection switches the form to new-customer mode.
            Name = Address = Email = HourlyRate = "";
            PaymentTerms = PaymentTermsOptions[0];
            Province = "";
            IsActive = true;
            foreach (var check in TaxChecks) check.IsChecked = false;
        }
        else
        {
            Name = value.Name;
            Address = value.Address;
            Email = value.Email;
            HourlyRate = value.HourlyRate.ToString(CultureInfo.InvariantCulture);
            PaymentTerms = value.PaymentTerms;
            Province = value.Province;
            IsActive = value.IsActive;
            foreach (var check in TaxChecks)
                check.IsChecked = value.TaxIds.Contains(check.Tax.Id);
        }
        _loadingCustomer = false;
    }

    partial void OnProvinceChanged(string value)
    {
        // Entering a province auto-checks the taxes that list it; manual edits to the checkboxes are kept afterwards.
        if (_loadingCustomer || string.IsNullOrWhiteSpace(value)) return;
        var province = value.Trim();
        foreach (var check in TaxChecks)
        {
            var provinces = check.Tax.Provinces
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (provinces.Length == 0) continue; // blank = never auto-selected; leave checkbox as-is
            check.IsChecked = provinces.Contains(province, StringComparer.OrdinalIgnoreCase);
        }
    }

    [RelayCommand]
    private void New() => SelectedCustomer = null;

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            StatusMessage = "Name is required.";
            return;
        }
        if (!TryRate(HourlyRate, "Hourly rate", out var hourly)) return;

        var customer = new Customer
        {
            Name = Name.Trim(),
            Address = Address,
            Email = Email,
            HourlyRate = hourly,
            TaxIds = TaxChecks.Where(c => c.IsChecked).Select(c => c.Tax.Id).ToList(),
            PaymentTerms = string.IsNullOrWhiteSpace(PaymentTerms) ? PaymentTermsOptions[0] : PaymentTerms.Trim(),
            Province = Province.Trim(),
            IsActive = IsActive,
        };

        if (SelectedCustomer is { } selected)
        {
            customer.Id = selected.Id;
            _repository.Update(customer);
            StatusMessage = "Customer saved.";
        }
        else
        {
            _repository.Add(customer);
            StatusMessage = "Customer added.";
        }
        Load();
        SelectedCustomer = Customers.FirstOrDefault(c => c.Id == customer.Id);
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedCustomer is not { } selected) return;
        try
        {
            _repository.Delete(selected.Id);
        }
        catch (InvalidOperationException)
        {
            StatusMessage = "Cannot delete: this customer appears on existing invoices. Deactivate it instead.";
            return;
        }
        StatusMessage = "Customer deleted.";
        SelectedCustomer = null;
        Load();
    }

    private bool TryRate(string text, string label, out decimal value)
    {
        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value) && value >= 0)
            return true;
        StatusMessage = $"{label} must be a non-negative number.";
        return false;
    }
}
