using System;
using System.Globalization;
using System.Linq;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Tests.Fakes;
using Xunit;

namespace InvoicingApp.Tests;

// Shares the "Culture" collection with CurrencyTextTests: both mutate process-wide CurrentCulture.
[Collection("Culture")]
public class TaxesViewModelTests
{
    private static (TaxesViewModel Vm, FakeTaxRepository Repo) Create()
    {
        var repo = new FakeTaxRepository();
        return (new TaxesViewModel(repo), repo);
    }

    [Fact]
    public void Save_NewTax_StoresPercentAsFraction()
    {
        var (vm, repo) = Create();
        vm.Name = "HST";
        vm.Rate = "13";
        vm.Registration = "RT0001";

        vm.SaveCommand.Execute(null);

        var tax = Assert.Single(repo.GetAll());
        Assert.Equal("HST", tax.Name);
        Assert.Equal(0.13m, tax.Rate);
        Assert.Equal("RT0001", tax.Registration);
        Assert.Equal("Tax added.", vm.StatusMessage);
    }

    [Fact]
    public void Save_BlankName_Refused()
    {
        var (vm, repo) = Create();
        vm.Rate = "13";
        vm.SaveCommand.Execute(null);
        Assert.Empty(repo.GetAll());
        Assert.Contains("Name", vm.StatusMessage);
    }

    [Fact]
    public void Save_InvalidRate_Refused()
    {
        var (vm, repo) = Create();
        vm.Name = "HST";
        vm.Rate = "abc";
        vm.SaveCommand.Execute(null);
        Assert.Empty(repo.GetAll());
        Assert.Contains("Rate", vm.StatusMessage);
    }

    [Fact]
    public void Save_CommaDecimalRate_AcceptedUnderCommaCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var (vm, repo) = Create();
            vm.Name = "MWST";
            vm.Rate = "13,5";

            vm.SaveCommand.Execute(null);

            Assert.Equal(0.135m, Assert.Single(repo.GetAll()).Rate);
            Assert.Equal("Tax added.", vm.StatusMessage);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Save_DotDecimalRate_StillAcceptedUnderInvariantCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var (vm, repo) = Create();
            vm.Name = "GST";
            vm.Rate = "13.5";

            vm.SaveCommand.Execute(null);

            Assert.Equal(0.135m, Assert.Single(repo.GetAll()).Rate);
            Assert.Equal("Tax added.", vm.StatusMessage);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void SelectingTax_PopulatesFormWithPercentRate()
    {
        var (vm, repo) = Create();
        repo.Add(new TaxDefinition { Name = "GST", Rate = 0.05m, Registration = "RT0002" });

        vm.SelectedTax = repo.GetAll().Single();

        Assert.Equal("GST", vm.Name);
        Assert.Equal("5", vm.Rate);
        Assert.Equal("RT0002", vm.Registration);
    }

    [Fact]
    public void Save_SelectedTax_UpdatesInPlace()
    {
        var (vm, repo) = Create();
        repo.Add(new TaxDefinition { Name = "GST", Rate = 0.05m });
        vm.SelectedTax = repo.GetAll().Single();

        vm.Rate = "6";
        vm.SaveCommand.Execute(null);

        var tax = Assert.Single(repo.GetAll());
        Assert.Equal(0.06m, tax.Rate);
        Assert.Equal("Tax saved.", vm.StatusMessage);
    }

    [Fact]
    public void Delete_ReferencedTax_RefusedWithMessage()
    {
        var (vm, repo) = Create();
        repo.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });
        repo.ReferencedIds.Add(repo.GetAll().Single().Id);
        vm.SelectedTax = repo.GetAll().Single();

        vm.DeleteCommand.Execute(null);

        Assert.Single(repo.GetAll());
        Assert.Contains("used by", vm.StatusMessage);
    }

    [Fact]
    public void Delete_UnreferencedTax_Removed()
    {
        var (vm, repo) = Create();
        repo.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });
        vm.SelectedTax = repo.GetAll().Single();

        vm.DeleteCommand.Execute(null);

        Assert.Empty(repo.GetAll());
    }

    [Fact]
    public void Save_RateOver100_Refused()
    {
        var (vm, repo) = Create();
        vm.Name = "HST";
        vm.Rate = "101";

        vm.SaveCommand.Execute(null);

        Assert.Empty(repo.GetAll());
        Assert.Contains("100%", vm.StatusMessage);
    }

    [Fact]
    public void Save_NormalizesProvincesList()
    {
        var (vm, repo) = Create();
        vm.Name = "PST";
        vm.Rate = "7";
        vm.Provinces = " bc ,,, AB ,";

        vm.SaveCommand.Execute(null);

        Assert.Equal("bc,AB", Assert.Single(repo.GetAll()).Provinces);
    }

    [Fact]
    public void SelectingTax_PopulatesProvinces()
    {
        var (vm, repo) = Create();
        repo.Add(new TaxDefinition { Name = "GST", Rate = 0.05m, Provinces = "AB, BC" });

        vm.SelectedTax = repo.GetAll().Single();

        Assert.Equal("AB, BC", vm.Provinces);
    }

    [Fact]
    public void SelectingTax_PopulatesRegistrationLabelAndAlwaysShow()
    {
        var (vm, repo) = Create();
        repo.Add(new TaxDefinition { Name = "HST", Rate = 0.13m, RegistrationLabel = "GST/HST", AlwaysShowOnInvoice = true });

        vm.SelectedTax = repo.GetAll().Single();

        Assert.Equal("GST/HST", vm.RegistrationLabel);
        Assert.True(vm.AlwaysShowOnInvoice);
    }

    [Fact]
    public void SelectingTax_BlankLabel_DefaultsToTaxName()
    {
        var (vm, repo) = Create();
        repo.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });

        vm.SelectedTax = repo.GetAll().Single();

        Assert.Equal("HST", vm.RegistrationLabel);
    }

    [Fact]
    public void Save_CustomLabel_StoredWithAlwaysShow()
    {
        var (vm, repo) = Create();
        vm.Name = "HST";
        vm.Rate = "13";
        vm.Registration = "RT0001";
        vm.RegistrationLabel = "GST/HST";
        vm.AlwaysShowOnInvoice = true;

        vm.SaveCommand.Execute(null);

        var tax = Assert.Single(repo.GetAll());
        Assert.Equal("GST/HST", tax.RegistrationLabel);
        Assert.True(tax.AlwaysShowOnInvoice);
    }

    [Fact]
    public void Save_LabelEqualToName_StoredBlankSoRenamesFollow()
    {
        var (vm, repo) = Create();
        vm.Name = "HST";
        vm.Rate = "13";
        vm.RegistrationLabel = " HST ";

        vm.SaveCommand.Execute(null);

        Assert.Equal("", Assert.Single(repo.GetAll()).RegistrationLabel);
    }
}
