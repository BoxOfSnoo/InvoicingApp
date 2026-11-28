using System;
using System.Linq;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Tests.Fakes;
using Xunit;

namespace InvoicingApp.Tests;

public class InvoiceListViewModelTests
{
    private static (InvoiceListViewModel Vm, FakeInvoiceRepository Invoices, FakeCustomerRepository Customers, FakeBusinessProfileRepository Profile, int HstId) Create()
    {
        var customers = new FakeCustomerRepository();
        var profile = new FakeBusinessProfileRepository { Stored = new BusinessProfile { Name = "Test Biz" } };
        var taxes = new FakeTaxRepository();
        taxes.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });
        var hstId = taxes.GetAll().Single().Id;
        var invoices = new FakeInvoiceRepository(customers, taxes);
        var vm = new InvoiceListViewModel(invoices, customers, profile, taxes);
        return (vm, invoices, customers, profile, hstId);
    }

    private static Customer AddCustomer(FakeCustomerRepository repo, string name = "Acme", int hstId = 0) =>
        new() { Name = name, HourlyRate = 85m, TaxIds = hstId == 0 ? [] : [hstId] };

    private Invoice CreateDraft(FakeCustomerRepository customers, FakeInvoiceRepository invoices)
    {
        var customer = AddCustomer(customers);
        customers.Add(customer);
        var invoice = new Invoice { CustomerId = customer.Id, InvoiceDate = new DateOnly(2026, 11, 27) };
        invoices.Add(invoice);
        return invoice;
    }

    [Fact]
    public void Save_NewDraft_AddsInvoice()
    {
        var (vm, invoices, customers, _, _) = Create();
        var customer = AddCustomer(customers);
        customers.Add(customer);

        vm.SelectedCustomer = customer;
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Quantity = 2;
        vm.Lines[0].UnitPrice = 100;
        vm.SaveCommand.Execute(null);

        var saved = Assert.Single(invoices.GetAll());
        Assert.Equal(InvoiceStatus.Draft, saved.Status);
        Assert.Equal(customer.Id, saved.CustomerId);
        Assert.Single(saved.Lines);
        Assert.Equal("Draft invoice created.", vm.StatusMessage);
        Assert.NotNull(vm.SelectedInvoice);
    }

    [Fact]
    public void Save_WithoutCustomer_Refused()
    {
        var (vm, invoices, _, _, _) = Create();
        vm.SaveCommand.Execute(null);
        Assert.Empty(invoices.GetAll());
        Assert.Contains("customer", vm.StatusMessage);
    }

    [Fact]
    public void AddLine_SetsDefaultPriceFromCustomerRate()
    {
        var (vm, invoices, customers, _, _) = Create();
        var customer = AddCustomer(customers);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);

        Assert.Equal(85m, Assert.Single(vm.Lines).UnitPrice);
    }

    [Fact]
    public void LineEdit_UpdatesTotalsLive()
    {
        var (vm, _, customers, _, hstId) = Create();
        var customer = AddCustomer(customers, hstId: hstId);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);
        var line = vm.Lines[0];
        line.Quantity = 10;
        line.UnitPrice = 100;

        Assert.Equal(1000m, vm.Totals.Subtotal);
        Assert.Equal(130m, vm.Totals.Taxes.Single().Amount);
        Assert.Equal(1130m, vm.Totals.GrandTotal);
    }

    [Fact]
    public void DemoteLine_MakesSummaryAndRollsUp()
    {
        var (vm, _, customers, _, hstId) = Create();
        var customer = AddCustomer(customers, hstId: hstId);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);   // future summary
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[1].Quantity = 2; vm.Lines[1].UnitPrice = 50;
        vm.Lines[2].Quantity = 3; vm.Lines[2].UnitPrice = 60;
        vm.DemoteLineCommand.Execute(vm.Lines[2]);   // level 1 (demote bottom-up so both are direct children)
        vm.DemoteLineCommand.Execute(vm.Lines[1]);   // level 1

        Assert.True(vm.Lines[0].IsSummary);
        Assert.Equal(1, vm.Lines[1].Level);
        Assert.Equal(5, vm.Lines[0].DisplayQuantity);
        Assert.Equal(56m, vm.Lines[0].DisplayUnitPrice);   // blended 280 / 5
        Assert.Equal(280m, vm.Lines[0].DisplayTotal);
        Assert.Equal(280m, vm.Totals.Subtotal);      // children never add on their own
    }

    [Fact]
    public void PromoteLine_DetachesFromSummary()
    {
        var (vm, _, customers, _, hstId) = Create();
        var customer = AddCustomer(customers, hstId: hstId);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[1].Quantity = 2; vm.Lines[1].UnitPrice = 50;
        vm.DemoteLineCommand.Execute(vm.Lines[1]);
        Assert.True(vm.Lines[0].IsSummary);

        vm.PromoteLineCommand.Execute(vm.Lines[1]);

        Assert.False(vm.Lines[0].IsSummary);
        Assert.Equal(0, vm.Lines[1].Level);
        // Raw values were never touched, so the former summary reverts to its own 0 × 0.
        Assert.Equal(100m, vm.Totals.Subtotal);
    }

    [Fact]
    public void AddSummaryLine_AppendsTitledLine()
    {
        var (vm, _, customers, _, _) = Create();
        var customer = AddCustomer(customers);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddSummaryLineCommand.Execute(null);

        var line = Assert.Single(vm.Lines);
        Assert.Equal("Summary", line.Description);
        Assert.Equal(0, line.Level);
        Assert.False(line.IsSummary);
    }

    [Fact]
    public void Save_SelectedDraft_UpdatesRepository()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.Notes = "Updated";
        vm.SaveCommand.Execute(null);

        Assert.Equal("Updated", invoices.Get(invoice.Id).Notes);
        Assert.Equal("Invoice saved.", vm.StatusMessage);
    }

    [Fact]
    public void Save_FinalizedInvoice_Blocked()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoices.Finalize(invoice.Id);
        vm.SelectedInvoice = invoice;

        vm.SaveCommand.Execute(null);

        Assert.Contains("cannot be edited", vm.StatusMessage);
        Assert.False(vm.IsDraft);
    }

    [Fact]
    public void AddLine_OnFinalized_Blocked()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoices.Finalize(invoice.Id);
        vm.SelectedInvoice = invoice;

        vm.AddLineCommand.Execute(null);

        Assert.Empty(vm.Lines);
    }

    [Fact]
    public void Finalize_ProfileIncomplete_Blocked()
    {
        var (vm, invoices, customers, profile, _) = Create();
        profile.Stored = new BusinessProfile { Name = "" };
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.FinalizeInvoiceCommand.Execute(null);

        Assert.Equal(InvoiceStatus.Draft, invoices.Get(invoice.Id).Status);
        Assert.Contains("business profile", vm.StatusMessage);
    }

    [Fact]
    public void Finalize_AssignsNumberAndStatus()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.FinalizeInvoiceCommand.Execute(null);

        var stored = invoices.Get(invoice.Id);
        Assert.Equal(InvoiceStatus.Finalized, stored.Status);
        Assert.Equal("Invoice00001", stored.Number);
        Assert.Contains("Invoice00001", vm.StatusMessage);
        Assert.False(vm.IsDraft);
    }

    [Fact]
    public void Finalize_CollisionSurfacesRepositoryMessage()
    {
        var (vm, invoices, customers, _, _) = Create();
        invoices.NumberCollision = _ => true;
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.FinalizeInvoiceCommand.Execute(null);

        Assert.Contains("already exists", vm.StatusMessage);
        Assert.Equal(InvoiceStatus.Draft, invoices.Get(invoice.Id).Status);
    }

    [Fact]
    public void MarkPaid_RequiresFinalized()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.MarkPaidCommand.Execute(null);

        Assert.Equal(InvoiceStatus.Draft, invoices.Get(invoice.Id).Status);
        Assert.NotNull(vm.StatusMessage);
    }

    [Fact]
    public void MarkPaid_OnFinalized_RecordsToday()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoices.Finalize(invoice.Id);
        vm.SelectedInvoice = invoice;

        vm.MarkPaidCommand.Execute(null);

        var stored = invoices.Get(invoice.Id);
        Assert.Equal(InvoiceStatus.Paid, stored.Status);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today), stored.PaymentDate);
    }

    [Fact]
    public void Delete_Draft_Removes()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.DeleteCommand.Execute(null);

        Assert.Empty(invoices.GetAll());
        Assert.Null(vm.SelectedInvoice);
    }

    [Fact]
    public void Delete_Finalized_Refused()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoices.Finalize(invoice.Id);
        vm.SelectedInvoice = invoice;

        vm.DeleteCommand.Execute(null);

        Assert.Single(invoices.GetAll());
        Assert.NotNull(vm.StatusMessage);
    }

    [Fact]
    public void SelectingInvoice_ShowsNumberInStatus()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoices.Finalize(invoice.Id);

        vm.SelectedInvoice = invoice;

        Assert.Contains("Invoice00001", vm.StatusText);
    }

    [Fact]
    public void RemoveLine_DropsFromTotals()
    {
        var (vm, _, customers, _, _) = Create();
        var customer = AddCustomer(customers);
        customers.Add(customer);
        vm.SelectedCustomer = customer;
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Quantity = 1;
        vm.Lines[0].UnitPrice = 100;
        vm.Lines[1].Quantity = 1;
        vm.Lines[1].UnitPrice = 50;

        vm.RemoveLineCommand.Execute(vm.Lines[0]);

        Assert.Single(vm.Lines);
        Assert.Equal(50m, vm.Totals.Subtotal);
    }
}
