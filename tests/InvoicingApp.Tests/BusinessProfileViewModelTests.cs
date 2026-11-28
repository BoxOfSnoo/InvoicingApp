using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;

namespace InvoicingApp.Tests;

public sealed class BusinessProfileViewModelTests
{
    [Fact]
    public void Load_FillsFieldsFromRepository()
    {
        var repo = new FakeBusinessProfileRepository
        {
            Stored = new BusinessProfile { Name = "JonCo", Address = "1 Main St", Email = "j@x.com", Phone = "555", PaymentTermsList = ["Due on receipt", "Net 30"] },
        };
        var vm = new BusinessProfileViewModel(repo);
        Assert.Equal("JonCo", vm.Name);
        Assert.Equal("Due on receipt\nNet 30", vm.PaymentTermsOptions);
    }

    [Fact]
    public void Save_PersistsAllFields()
    {
        var repo = new FakeBusinessProfileRepository();
        var vm = new BusinessProfileViewModel(repo)
        {
            Name = "JonCo",
            Address = "1 Main St",
            Email = "jon@jonco.dev",
            Phone = "555-1234",
            PaymentTermsOptions = "Due on receipt\nNet 15\n  Net 30  \n\n",
        };
        vm.SaveCommand.Execute(null);

        Assert.Equal("JonCo", repo.Stored.Name);
        Assert.Equal("1 Main St", repo.Stored.Address);
        Assert.Equal(["Due on receipt", "Net 15", "Net 30"], repo.Stored.PaymentTermsList);
        Assert.Equal("Business profile saved.", vm.StatusMessage);
    }

    [Fact]
    public void IsComplete_FalseWhenNameBlank()
    {
        var vm = new BusinessProfileViewModel(new FakeBusinessProfileRepository());
        Assert.False(vm.IsComplete);

        vm.Name = "JonCo";
        Assert.True(vm.IsComplete);
    }
}
