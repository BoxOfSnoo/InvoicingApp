using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class BusinessProfileViewModel : ObservableObject
{
    private readonly IBusinessProfileRepository _repository;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _phone = "";
    [ObservableProperty] private string _paymentTermsOptions = "";
    [ObservableProperty] private string? _statusMessage;

    /// <summary>Finalization/export requires a business name on file.</summary>
    public bool IsComplete => !string.IsNullOrWhiteSpace(Name);

    public BusinessProfileViewModel(IBusinessProfileRepository repository)
    {
        _repository = repository;
        var profile = repository.Get();
        Name = profile.Name;
        Address = profile.Address;
        Email = profile.Email;
        Phone = profile.Phone;
        PaymentTermsOptions = string.Join("\n", profile.PaymentTermsList);
    }

    [RelayCommand]
    private void Save()
    {
        _repository.Save(new BusinessProfile
        {
            Name = Name,
            Address = Address,
            Email = Email,
            Phone = Phone,
            PaymentTermsList = PaymentTermsOptions.Split("\n", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList(),
        });
        OnPropertyChanged(nameof(IsComplete));
        StatusMessage = "Business profile saved.";
    }
}
