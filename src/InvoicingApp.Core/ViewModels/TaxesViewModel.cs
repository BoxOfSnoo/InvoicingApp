using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class TaxesViewModel : ObservableObject
{
    private readonly ITaxRepository _repository;

    public ObservableCollection<TaxDefinition> Taxes { get; } = [];

    [ObservableProperty] public partial TaxDefinition? SelectedTax { get; set; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Rate { get; set; } = "";
    [ObservableProperty] public partial string Registration { get; set; } = "";
    /// <summary>Footer label for the registration number; blank means the tax name.</summary>
    [ObservableProperty] public partial string RegistrationLabel { get; set; } = "";
    [ObservableProperty] public partial bool AlwaysShowOnInvoice { get; set; }
    [ObservableProperty] public partial string Provinces { get; set; } = "";
    [ObservableProperty] public partial string? StatusMessage { get; set; }

    public TaxesViewModel(ITaxRepository repository)
    {
        _repository = repository;
        Load();
    }

    private void Load()
    {
        Taxes.Clear();
        foreach (var tax in _repository.GetAll())
            Taxes.Add(tax);
    }

    partial void OnSelectedTaxChanged(TaxDefinition? value)
    {
        if (value is null)
        {
            Name = Rate = Registration = RegistrationLabel = Provinces = "";
            AlwaysShowOnInvoice = false;
            return;
        }

        Name = value.Name;
        // Users enter tax rates as percents (13), the model stores fractions (0.13).
        Rate = (value.Rate * 100).ToString("0.###", CultureInfo.InvariantCulture);
        Registration = value.Registration;
        // The box defaults to the tax name when no custom label is stored.
        RegistrationLabel = value.RegistrationLabel != "" ? value.RegistrationLabel : value.Name;
        AlwaysShowOnInvoice = value.AlwaysShowOnInvoice;
        Provinces = value.Provinces;
    }

    [RelayCommand]
    private void New() => SelectedTax = null;

    [RelayCommand]
    private void Save()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            StatusMessage = "Name is required.";
            return;
        }

        decimal rate;
        if (!decimal.TryParse(Rate, NumberStyles.Number, CultureInfo.InvariantCulture, out rate) || rate < 0)
        {
            StatusMessage = "Rate must be a non-negative number.";
            return;
        }

        if (rate > 100)
        {
            StatusMessage = "Rate cannot exceed 100%.";
            return;
        }

        var label = RegistrationLabel.Trim();
        // Storing the name itself would freeze the label when the tax is later renamed.
        if (label == Name.Trim()) label = "";

        var tax = new TaxDefinition
        {
            Name = Name.Trim(),
            Rate = rate / 100m,
            Registration = Registration.Trim(),
            RegistrationLabel = label,
            AlwaysShowOnInvoice = AlwaysShowOnInvoice,
            Provinces = string.Join(",", Provinces.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)),
        };

        if (SelectedTax is { } selected)
        {
            tax.Id = selected.Id;
            _repository.Update(tax);
            StatusMessage = "Tax saved.";
        }
        else
        {
            _repository.Add(tax);
            StatusMessage = "Tax added.";
        }

        Load();
        SelectedTax = null;
        SelectedTax = Taxes.FirstOrDefault(t => t.Id == tax.Id);
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedTax is not { } selected) return;
        try
        {
            _repository.Delete(selected.Id);
        }
        catch (InvalidOperationException)
        {
            StatusMessage = "Cannot delete: this tax is used by a customer or a saved invoice.";
            return;
        }

        StatusMessage = "Tax deleted.";
        SelectedTax = null;
        Load();
    }
}
