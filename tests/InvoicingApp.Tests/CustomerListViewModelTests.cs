using System.Linq;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Tests.Fakes;
using Xunit;

namespace InvoicingApp.Tests;

public class CustomerListViewModelTests
{
    private static (CustomerListViewModel Vm, FakeCustomerRepository Repo, FakeTaxRepository Taxes, int HstId, int GstId, int PstId) Create()
    {
        var repo = new FakeCustomerRepository();
        var taxes = new FakeTaxRepository();
        taxes.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });
        taxes.Add(new TaxDefinition { Name = "GST", Rate = 0.05m });
        taxes.Add(new TaxDefinition { Name = "PST", Rate = 0.07m });
        var ids = taxes.GetAll().Select(t => t.Id).ToList();
        return (new CustomerListViewModel(repo, taxes, new FakeBusinessProfileRepository()), repo, taxes, ids[0], ids[1], ids[2]);
    }

    [Fact]
    public void Save_NewCustomer_AddsToRepository()
    {
        var (vm, repo, _, hstId, _, _) = Create();
        vm.Name = "Acme Corp";
        vm.Email = "ap@acme.test";
        vm.HourlyRate = "85";
        vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked = true;

        vm.SaveCommand.Execute(null);

        var saved = Assert.Single(repo.GetAll());
        Assert.Equal("Acme Corp", saved.Name);
        Assert.Equal(85m, saved.HourlyRate);
        Assert.Equal([hstId], saved.TaxIds);
        Assert.Equal("Due on receipt", saved.PaymentTerms);
        Assert.True(saved.IsActive);
        Assert.Equal("Customer added.", vm.StatusMessage);
    }

    [Fact]
    public void Save_MultipleTaxes_AllStored()
    {
        var (vm, repo, _, _, gstId, pstId) = Create();
        vm.Name = "BC Ltd";
        vm.HourlyRate = "0";
        vm.TaxChecks.Single(t => t.Tax.Id == gstId).IsChecked = true;
        vm.TaxChecks.Single(t => t.Tax.Id == pstId).IsChecked = true;

        vm.SaveCommand.Execute(null);

        Assert.Equal([gstId, pstId], Assert.Single(repo.GetAll()).TaxIds);
    }

    [Fact]
    public void Save_NoTaxes_ValidCustomer()
    {
        var (vm, repo, _, _, _, _) = Create();
        vm.Name = "Exempt Inc";
        vm.HourlyRate = "50";

        vm.SaveCommand.Execute(null);

        Assert.Empty(Assert.Single(repo.GetAll()).TaxIds);
    }

    [Fact]
    public void Save_PaymentTerms_Stored()
    {
        var (vm, repo, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "0";
        vm.PaymentTerms = "Net 45";

        vm.SaveCommand.Execute(null);

        Assert.Equal("Net 45", Assert.Single(repo.GetAll()).PaymentTerms);
    }

    [Fact]
    public void Rounding_DefaultsToQuarterHourUp_ForNewCustomers()
    {
        var (vm, repo, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "0";

        vm.SaveCommand.Execute(null);

        var saved = Assert.Single(repo.GetAll());
        Assert.Equal(15, saved.RoundingIncrementMinutes);
        Assert.Equal(Core.RoundingDirection.Up, saved.RoundingDirection);
    }

    [Fact]
    public void Rounding_RoundTripsThroughSelection()
    {
        var (vm, repo, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "0";
        vm.RoundingIncrement = "30 minutes";
        vm.RoundingDirection = "Nearest";

        vm.SaveCommand.Execute(null);
        vm.SelectedCustomer = repo.GetAll().Single();

        Assert.Equal("30 minutes", vm.RoundingIncrement);
        Assert.Equal("Nearest", vm.RoundingDirection);

        vm.SaveCommand.Execute(null);

        var saved = repo.GetAll().Single();
        Assert.Equal(30, saved.RoundingIncrementMinutes);
        Assert.Equal(Core.RoundingDirection.Nearest, saved.RoundingDirection);
    }

    [Fact]
    public void Save_BlankTerms_DefaultToDueOnReceipt()
    {
        var (vm, repo, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "0";
        vm.PaymentTerms = "   ";

        vm.SaveCommand.Execute(null);

        Assert.Equal("Due on receipt", Assert.Single(repo.GetAll()).PaymentTerms);
    }

    [Fact]
    public void Save_BlankName_Refused()
    {
        var (vm, repo, _, _, _, _) = Create();
        vm.SaveCommand.Execute(null);
        Assert.Empty(repo.GetAll());
        Assert.Contains("Name", vm.StatusMessage);
    }

    [Fact]
    public void Save_InvalidRate_Refused()
    {
        var (vm, repo, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "abc";
        vm.SaveCommand.Execute(null);
        Assert.Empty(repo.GetAll());
        Assert.Contains("Hourly rate", vm.StatusMessage);
    }

    [Fact]
    public void Save_SelectedCustomer_UpdatesInPlace()
    {
        var (vm, repo, _, hstId, _, _) = Create();
        var customer = new Customer { Name = "Old", TaxIds = [hstId] };
        repo.Add(customer);
        vm.SelectedCustomer = customer;

        vm.Name = "New Name";
        vm.SaveCommand.Execute(null);

        Assert.Equal("New Name", Assert.Single(repo.GetAll()).Name);
        Assert.Equal("Customer saved.", vm.StatusMessage);
    }

    [Fact]
    public void Save_Deactivated_ExcludedFromActiveOnlyList()
    {
        var (vm, repo, _, _, _, _) = Create();
        var customer = new Customer { Name = "Gone" };
        repo.Add(customer);
        vm.SelectedCustomer = customer;

        vm.IsActive = false;
        vm.SaveCommand.Execute(null);

        Assert.Empty(repo.GetAll(activeOnly: true));
        Assert.Single(repo.GetAll());
    }

    [Fact]
    public void Delete_ReferencedCustomer_RefusedWithMessage()
    {
        var (vm, repo, _, _, _, _) = Create();
        var customer = new Customer { Name = "Kept" };
        repo.Add(customer);
        repo.ReferencedIds.Add(customer.Id);
        vm.SelectedCustomer = customer;

        vm.DeleteCommand.Execute(null);

        Assert.Single(repo.GetAll());
        Assert.Contains("invoices", vm.StatusMessage);
    }

    [Fact]
    public void Delete_UnreferencedCustomer_Removed()
    {
        var (vm, repo, _, _, _, _) = Create();
        var customer = new Customer { Name = "Bye" };
        repo.Add(customer);
        vm.SelectedCustomer = customer;

        vm.DeleteCommand.Execute(null);

        Assert.Empty(repo.GetAll());
    }

    [Fact]
    public void SelectingCustomer_PopulatesEditFieldsAndChecks()
    {
        var (vm, repo, _, hstId, gstId, pstId) = Create();
        var customer = new Customer
        {
            Name = "Sel",
            Email = "sel@x.test",
            HourlyRate = 42.5m,
            TaxIds = [gstId, pstId],
            PaymentTerms = "Net 30",
            IsActive = false,
        };
        repo.Add(customer);

        vm.SelectedCustomer = customer;

        Assert.Equal("Sel", vm.Name);
        Assert.Equal("sel@x.test", vm.Email);
        Assert.Equal(CurrencyText.Format(42.5m), vm.HourlyRate);
        Assert.Equal("Net 30", vm.PaymentTerms);
        Assert.False(vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked);
        Assert.True(vm.TaxChecks.Single(t => t.Tax.Id == gstId).IsChecked);
        Assert.True(vm.TaxChecks.Single(t => t.Tax.Id == pstId).IsChecked);
        Assert.False(vm.IsActive);
    }

    [Fact]
    public void Save_UntouchedRate_KeepsStoredPrecision()
    {
        var (vm, repo, _, _, _, _) = Create();
        var customer = new Customer { Name = "Precise", HourlyRate = 42.567m };
        repo.Add(customer);
        vm.SelectedCustomer = customer;

        vm.SaveCommand.Execute(null);   // box shows 2 decimals; stored rate must not be rounded

        Assert.Equal(42.567m, repo.GetAll().Single(c => c.Name == "Precise").HourlyRate);
    }

    [Fact]
    public void New_ClearsForm()
    {
        var (vm, repo, _, hstId, _, _) = Create();
        var customer = new Customer { Name = "Sel", TaxIds = [hstId], PaymentTerms = "Net 60" };
        repo.Add(customer);
        vm.SelectedCustomer = customer;

        vm.NewCommand.Execute(null);

        Assert.Null(vm.SelectedCustomer);
        Assert.Equal("", vm.Name);
        Assert.Equal("Due on receipt", vm.PaymentTerms);
        Assert.All(vm.TaxChecks, t => Assert.False(t.IsChecked));
    }

    [Fact]
    public void Province_AutoChecksMatchingTaxes()
    {
        var repo = new FakeCustomerRepository();
        var taxes = new FakeTaxRepository();
        taxes.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });
        taxes.Add(new TaxDefinition { Name = "GST", Rate = 0.05m, Provinces = "AB, BC" });
        taxes.Add(new TaxDefinition { Name = "PST", Rate = 0.07m, Provinces = "BC" });
        var ids = taxes.GetAll().Select(t => t.Id).ToList();
        var (hstId, gstId, pstId) = (ids[0], ids[1], ids[2]);
        var vm = new CustomerListViewModel(repo, taxes, new FakeBusinessProfileRepository());
        vm.Name = "BC Ltd";
        vm.HourlyRate = "0";

        vm.Province = "bc";

        Assert.True(vm.TaxChecks.Single(t => t.Tax.Id == gstId).IsChecked);
        Assert.True(vm.TaxChecks.Single(t => t.Tax.Id == pstId).IsChecked);
        Assert.False(vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked); // HST lists no provinces -> untouched (was false)

        vm.SaveCommand.Execute(null);

        Assert.Equal([gstId, pstId], Assert.Single(repo.GetAll()).TaxIds);
        Assert.Equal("bc", Assert.Single(repo.GetAll()).Province);
    }

    [Fact]
    public void Province_BlankOrCleared_LeavesChecksUnchanged()
    {
        var (vm, _, _, hstId, _, _) = Create();
        vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked = true;

        vm.Province = "  ";

        Assert.True(vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked);
    }

    [Fact]
    public void PaymentTermsOptions_ComeFromBusinessProfile()
    {
        var repo = new FakeCustomerRepository();
        var taxes = new FakeTaxRepository();
        var profile = new FakeBusinessProfileRepository { Stored = new BusinessProfile { Name = "X", PaymentTermsList = ["Cash", "Net 10"] } };
        var vm = new CustomerListViewModel(repo, taxes, profile);

        Assert.Equal(["Cash", "Net 10"], vm.PaymentTermsOptions);

        vm.Name = "A";
        vm.HourlyRate = "0";
        vm.PaymentTerms = "  ";
        vm.SaveCommand.Execute(null);
        Assert.Equal("Cash", Assert.Single(repo.GetAll()).PaymentTerms); // blank falls back to first option
    }

    [Fact]
    public void SelectingCustomer_DoesNotOverwriteChecksViaProvince()
    {
        var (vm, repo, _, hstId, _, _) = Create();
        var customer = new Customer { Name = "Sel", TaxIds = [hstId], Province = "ON" };
        repo.Add(customer);
        vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked = true;

        vm.SelectedCustomer = customer;

        Assert.Equal("ON", vm.Province);
        Assert.True(vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked); // guard: load does not re-trigger auto-check
    }

    [Fact]
    public void FieldEdits_MarkCustomerDirty()
    {
        var (vm, _, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "85";
        vm.SaveCommand.Execute(null);
        Assert.False(vm.IsDirty);

        vm.Name = "Acme II";
        Assert.True(vm.IsDirty);
        vm.Address = "1 Main St";
        vm.Email = "ap@acme.test";
        vm.HourlyRate = "90";
        vm.PaymentTerms = "Net 45";
        vm.Province = "ON";
        vm.IsActive = false;
        vm.RoundingIncrement = "30 minutes";
        vm.RoundingDirection = "Nearest";
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void TaxCheckToggle_MarksCustomerDirty()
    {
        var (vm, _, _, hstId, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "85";
        vm.SaveCommand.Execute(null);
        Assert.False(vm.IsDirty);

        vm.TaxChecks.Single(t => t.Tax.Id == hstId).IsChecked = true;
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void Save_ClearsCustomerDirty()
    {
        var (vm, _, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "85";
        vm.SaveCommand.Execute(null);
        Assert.False(vm.IsDirty);

        vm.Name = "Acme II";
        vm.SaveCommand.Execute(null);
        Assert.False(vm.IsDirty);
        Assert.Equal("Acme II", vm.Name); // reloaded from the saved record
    }

    [Fact]
    public void NewCommand_ClearsDirty_NewCustomerEdits_MarkDirty()
    {
        var (vm, _, _, _, _, _) = Create();
        vm.Name = "A";
        vm.HourlyRate = "85";
        vm.SaveCommand.Execute(null);
        vm.Name = "A II";
        Assert.True(vm.IsDirty);

        vm.NewCommand.Execute(null);
        Assert.False(vm.IsDirty);

        vm.Name = "B";
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void TrySave_ReturnsTrueAndFalseWithMessage()
    {
        var (vm, _, _, _, _, _) = Create();
        vm.Name = "Acme";
        vm.HourlyRate = "85";
        Assert.True(vm.TrySave());
        Assert.False(vm.IsDirty);

        vm.NewCommand.Execute(null);
        vm.Name = "B";
        vm.HourlyRate = "not a number";
        Assert.False(vm.TrySave());
        Assert.Equal("Hourly rate must be a non-negative number.", vm.StatusMessage);
        Assert.True(vm.IsDirty); // refused save leaves the edits in place
    }
}
