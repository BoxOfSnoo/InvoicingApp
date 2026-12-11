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
    [ObservableProperty] public partial bool IsChecked { get; set; }

    public TaxCheckItem(TaxDefinition tax, bool isChecked)
    {
        Tax = tax;
        IsChecked = isChecked;
    }
}

public partial class CustomerListViewModel : ObservableObject
{
    private readonly ICustomerRepository _repository;
    private readonly ITaxRepository _taxRepository;
    private readonly IBusinessProfileRepository _profileRepository;

    public ObservableCollection<Customer> Customers { get; } = [];
    public ObservableCollection<TaxCheckItem> TaxChecks { get; } = [];

    [ObservableProperty] public partial Customer? SelectedCustomer { get; set; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Address { get; set; } = "";
    [ObservableProperty] public partial string Email { get; set; } = "";
    [ObservableProperty] public partial string HourlyRate { get; set; } = "";
    [ObservableProperty] public partial string PaymentTerms { get; set; } = "Due on receipt";
    [ObservableProperty] public partial string Province { get; set; } = "";
    [ObservableProperty] public partial bool IsActive { get; set; } = true;
    [ObservableProperty] public partial string? StatusMessage { get; set; }

    /// <summary>Rounding applied when pulling tracked time entries for this customer.</summary>
    public IReadOnlyList<string> RoundingIncrementOptions { get; } = ["No rounding", "15 minutes", "30 minutes"];
    public IReadOnlyList<string> RoundingDirectionOptions { get; } = ["Up", "Nearest"];
    [ObservableProperty] public partial string RoundingIncrement { get; set; } = "15 minutes";
    [ObservableProperty] public partial string RoundingDirection { get; set; } = "Up";

    private static string IncrementLabel(int minutes) => minutes switch
    {
        0 => "No rounding",
        30 => "30 minutes",
        _ => "15 minutes",
    };

    private static int IncrementMinutes(string label) => label switch
    {
        "No rounding" => 0,
        "30 minutes" => 30,
        _ => 15,
    };

    /// <summary>Payment terms options maintained in the business profile; the first is the default.</summary>
    public IReadOnlyList<string> PaymentTermsOptions =>
        // shortcut: snapshot per read; profile edits elsewhere show up on the next selection change
        _profileRepository.Get().PaymentTermsList is { Count: > 0 } list ? list : ["Due on receipt"];

    private bool _loadingCustomer;

    private bool _dirty;

    /// <summary>Views prompt Save/Discard/Cancel before leaving; cleared on load and save.</summary>
    public bool IsDirty => _dirty;

    /// <summary>Rate of the loaded customer before formatting, so saving an untouched box does not
    /// round a stored rate that has more decimals than the currency display shows.</summary>
    private decimal? _loadedRate;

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
        {
            var check = new TaxCheckItem(tax, isChecked: false);
            // User clicks on a tax checkbox are edits; the loading paths set IsChecked with the flag up.
            check.PropertyChanged += (_, _) => { if (!_loadingCustomer) _dirty = true; };
            TaxChecks.Add(check);
        }
    }

    partial void OnSelectedCustomerChanged(Customer? value)
    {
        _loadingCustomer = true;
        if (value is null)
        {
            // Deselection switches the form to new-customer mode.
            Name = Address = Email = HourlyRate = "";
            _loadedRate = null;
            PaymentTerms = PaymentTermsOptions[0];
            Province = "";
            IsActive = true;
            RoundingIncrement = "15 minutes";
            RoundingDirection = "Up";
            foreach (var check in TaxChecks) check.IsChecked = false;
        }
        else
        {
            Name = value.Name;
            Address = value.Address;
            Email = value.Email;
            HourlyRate = CurrencyText.Format(value.HourlyRate);
            _loadedRate = value.HourlyRate;
            PaymentTerms = value.PaymentTerms;
            Province = value.Province;
            IsActive = value.IsActive;
            RoundingIncrement = IncrementLabel(value.RoundingIncrementMinutes);
            RoundingDirection = value.RoundingDirection == Core.RoundingDirection.Nearest ? "Nearest" : "Up";
            foreach (var check in TaxChecks)
                check.IsChecked = value.TaxIds.Contains(check.Tax.Id);
        }

        _loadingCustomer = false;
        _dirty = false;
        OnPropertyChanged(nameof(IsSaved));
    }

    /// <summary>False while the form holds an unsaved new customer; delete needs a persisted row.</summary>
    public bool IsSaved => SelectedCustomer is not null;

    partial void OnNameChanged(string value) { if (!_loadingCustomer) _dirty = true; }
    partial void OnAddressChanged(string value) { if (!_loadingCustomer) _dirty = true; }
    partial void OnEmailChanged(string value) { if (!_loadingCustomer) _dirty = true; }
    partial void OnHourlyRateChanged(string value) { if (!_loadingCustomer) _dirty = true; }
    partial void OnPaymentTermsChanged(string value) { if (!_loadingCustomer) _dirty = true; }
    partial void OnIsActiveChanged(bool value) { if (!_loadingCustomer) _dirty = true; }
    partial void OnRoundingIncrementChanged(string value) { if (!_loadingCustomer) _dirty = true; }
    partial void OnRoundingDirectionChanged(string value) { if (!_loadingCustomer) _dirty = true; }

    partial void OnProvinceChanged(string value)
    {
        if (_loadingCustomer) return;
        _dirty = true;
        // Entering a province auto-checks the taxes that list it; manual edits to the checkboxes are kept afterwards.
        if (string.IsNullOrWhiteSpace(value)) return;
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

    /// <summary>Persists the editor; false = validation failure (StatusMessage says
    /// why), true = saved and editor state clean.</summary>
    public bool TrySave()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            StatusMessage = "Name is required.";
            return false;
        }

        if (!TryRate(HourlyRate, "Hourly rate", out var hourly)) return false;

        // The box shows 2 decimals; an untouched box must not round a rate stored with more.
        if (_loadedRate is { } loaded && HourlyRate == CurrencyText.Format(loaded)) hourly = loaded;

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
            RoundingIncrementMinutes = IncrementMinutes(RoundingIncrement),
            RoundingDirection = RoundingDirection == "Nearest" ? Core.RoundingDirection.Nearest : Core.RoundingDirection.Up,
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

        _dirty = false;
        Load();
        SelectedCustomer = Customers.FirstOrDefault(c => c.Id == customer.Id);
        return true;
    }

    [RelayCommand]
    private void Save() => TrySave();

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
        if (CurrencyText.TryParse(text, out value) && value >= 0)
            return true;
        StatusMessage = $"{label} must be a non-negative number.";
        return false;
    }
}
