using System;
using System.Linq;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Tests.Fakes;
using Xunit;

namespace InvoicingApp.Tests;

public class InvoiceListViewModelTests
{
    private sealed record Harness(
        InvoiceListViewModel Vm,
        FakeInvoiceRepository Invoices,
        FakeCustomerRepository Customers,
        FakeBusinessProfileRepository Profile,
        FakeTaxRepository Taxes,
        int HstId,
        FakeSolidtimeConnector Solidtime,
        FakeSettingsRepository Settings);

    private static Harness CreateHarness()
    {
        var customers = new FakeCustomerRepository();
        var profile = new FakeBusinessProfileRepository { Stored = new BusinessProfile { Name = "Test Biz" } };
        var taxes = new FakeTaxRepository();
        taxes.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });
        var hstId = taxes.GetAll().Single().Id;
        var invoices = new FakeInvoiceRepository(customers, taxes);
        var solidtime = new FakeSolidtimeConnector();
        var settings = new FakeSettingsRepository();
        var vm = new InvoiceListViewModel(invoices, customers, profile, taxes, solidtime, settings);
        return new Harness(vm, invoices, customers, profile, taxes, hstId, solidtime, settings);
    }

    private static (InvoiceListViewModel Vm, FakeInvoiceRepository Invoices, FakeCustomerRepository Customers, FakeBusinessProfileRepository Profile, int HstId) Create()
    {
        var h = CreateHarness();
        return (h.Vm, h.Invoices, h.Customers, h.Profile, h.HstId);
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
    public void DemoteLine_UnderNoteOrSubtotal_Refused()
    {
        var (vm, _, customers, _, _) = Create();
        AddCustomer(customers); // unused; keeps the editor in a consistent state

        vm.AddNoteCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        var line = vm.Lines[1];
        line.Quantity = 2;
        line.UnitPrice = 50;

        vm.DemoteLineCommand.Execute(line);
        Assert.Equal(0, line.Level);

        vm.AddSubtotalCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        var second = vm.Lines[3];
        vm.DemoteLineCommand.Execute(second);
        Assert.Equal(0, second.Level);
    }

    [Fact]
    public void SelectInvoice_DeactivatedCustomer_StillResolvesAndSaves()
    {
        var (vm, invoices, customers, _, _) = Create();
        var customer = AddCustomer(customers);
        customers.Add(customer);
        var invoice = new Invoice { CustomerId = customer.Id, InvoiceDate = new DateOnly(2026, 11, 27) };
        invoices.Add(invoice);

        customer.IsActive = false;
        customers.Update(customer);

        vm.SelectedInvoice = invoice;
        Assert.NotNull(vm.SelectedCustomer);
        vm.SaveCommand.Execute(null);
        Assert.Equal("Invoice saved.", vm.StatusMessage);
    }

    [Fact]
    public void Save_ExistingDraft_PersistsAddedLines()
    {
        var dbPath = SqliteDatabaseTests.TempDbPath();
        var db = new InvoicingApp.Data.SqliteDatabase(dbPath);
        var customers = new InvoicingApp.Data.SqliteCustomerRepository(db);
        var taxes = new InvoicingApp.Data.SqliteTaxRepository(db);
        var invoices = new InvoicingApp.Data.SqliteInvoiceRepository(db);
        var customer = new Customer { Name = "Acme", HourlyRate = 85m };
        customers.Add(customer);
        var draft = new Invoice
        {
            CustomerId = customer.Id,
            Lines = [new InvoiceLine { Description = "Existing", Quantity = 1, UnitPrice = 10m }],
        };
        invoices.Add(draft);

        var vm = new InvoiceListViewModel(invoices, customers,
            new InvoicingApp.Data.SqliteBusinessProfileRepository(db), taxes,
            new FakeSolidtimeConnector(), new FakeSettingsRepository());
        vm.SelectedInvoice = invoices.Get(draft.Id);
        Assert.NotNull(vm.SelectedInvoice);
        Assert.Single(vm.Lines);
        vm.AddLineCommand.Execute(null);
        Assert.Equal(2, vm.Lines.Count);
        vm.Lines[1].Quantity = 2;
        vm.Lines[1].UnitPrice = 50m;

        // Live totals include the line added after selecting the stored draft.
        Assert.Equal(110m, vm.Totals!.Subtotal);

        vm.SaveCommand.Execute(null);

        var stored = invoices.Get(draft.Id);
        Assert.Equal(2, stored.Lines.Count);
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
    public void Save_SecondDraft_FirstDraftLinesUntouched()
    {
        var dbPath = SqliteDatabaseTests.TempDbPath();
        var db = new InvoicingApp.Data.SqliteDatabase(dbPath);
        var customers = new InvoicingApp.Data.SqliteCustomerRepository(db);
        var taxes = new InvoicingApp.Data.SqliteTaxRepository(db);
        var invoices = new InvoicingApp.Data.SqliteInvoiceRepository(db);
        var customer = new Customer { Name = "Acme", HourlyRate = 85m };
        customers.Add(customer);
        var vm = new InvoiceListViewModel(invoices, customers,
            new InvoicingApp.Data.SqliteBusinessProfileRepository(db), taxes,
            new FakeSolidtimeConnector(), new FakeSettingsRepository());

        // First draft: one line.
        vm.SelectedCustomer = customer;
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Description = "A work";
        vm.Lines[0].Quantity = 1;
        vm.Lines[0].UnitPrice = 10m;
        vm.SaveCommand.Execute(null);
        var firstId = vm.SelectedInvoice!.Id;

        // Second draft: New Invoice, different line.
        vm.NewCommand.Execute(null);
        vm.SelectedCustomer = customer;
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Description = "B work";
        vm.Lines[0].Quantity = 2;
        vm.Lines[0].UnitPrice = 20m;
        vm.SaveCommand.Execute(null);
        var secondId = vm.SelectedInvoice!.Id;

        var first = invoices.Get(firstId)!;
        var second = invoices.Get(secondId)!;
        Assert.Equal("A work", Assert.Single(first.Lines).Description);
        Assert.Equal("B work", Assert.Single(second.Lines).Description);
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
    public void BusinessName_ComesFromCachedProfile_RefreshedOnEditorLoad()
    {
        var (vm, invoices, customers, profile, _) = Create();
        Assert.Equal("Test Biz", vm.BusinessName);

        profile.Stored = new BusinessProfile { Name = "Renamed Biz" };
        vm.SelectedInvoice = CreateDraft(customers, invoices);

        Assert.Equal("Renamed Biz", vm.BusinessName);
    }

    [Fact]
    public void TaxAddedAfterEditorLoad_AppliesOnNextSelection_NotMidEdit()
    {
        var customers = new FakeCustomerRepository();
        var taxes = new FakeTaxRepository();
        var invoices = new FakeInvoiceRepository(customers, taxes);
        var vm = new InvoiceListViewModel(invoices, customers,
            new FakeBusinessProfileRepository(), taxes,
            new FakeSolidtimeConnector(), new FakeSettingsRepository());
        var customer = new Customer { Name = "Acme" };
        customers.Add(customer);
        var invoice = new Invoice { CustomerId = customer.Id, InvoiceDate = new DateOnly(2026, 12, 1) };
        invoices.Add(invoice);
        vm.SelectedInvoice = invoice; // editor load primes the cache: no taxes exist yet

        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Quantity = 1;
        vm.Lines[0].UnitPrice = 100m;
        Assert.Equal(100m, vm.Totals!.GrandTotal);

        var gst = new TaxDefinition { Name = "GST", Rate = 0.05m };
        taxes.Add(gst);
        customer.TaxIds = [gst.Id]; // SelectedCustomer is the repository's instance
        vm.Lines[0].Description = "edited"; // per-keystroke recompute
        Assert.Equal(100m, vm.Totals.GrandTotal); // cache stays stale until reload, by design

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoices.Get(invoice.Id); // editor reload refreshes the cache

        Assert.Equal(105m, vm.Totals!.GrandTotal);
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
        vm.Lines[0].UnitPrice = 56;        // the rate lives on the summary line
        vm.Lines[1].Quantity = 2;
        vm.Lines[2].Quantity = 3;
        vm.DemoteLineCommand.Execute(vm.Lines[2]);   // level 1 (demote bottom-up so both are direct children)
        vm.DemoteLineCommand.Execute(vm.Lines[1]);   // level 1

        Assert.True(vm.Lines[0].IsSummary);
        Assert.Equal(1, vm.Lines[1].Level);
        Assert.Equal(5, vm.Lines[0].DisplayQuantity);
        Assert.Equal(56m, vm.Lines[0].DisplayUnitPrice);   // the summary's own rate
        Assert.Equal(280m, vm.Lines[0].DisplayTotal);
        Assert.Equal(280m, vm.Totals.Subtotal);      // children never add on their own
    }

    [Fact]
    public void DemoteLine_TransfersParentQtyToEmptyFirstChild()
    {
        var (vm, _, customers, _, hstId) = Create();
        var customer = AddCustomer(customers, hstId: hstId);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Quantity = 5;
        vm.Lines[0].UnitPrice = 100;
        vm.DemoteLineCommand.Execute(vm.Lines[1]);

        Assert.Equal(5, vm.Lines[1].Quantity);       // the child now owns the quantity
        Assert.Equal(0, vm.Lines[0].Quantity);       // the parent keeps only its rate
        Assert.Equal(5, vm.Lines[0].DisplayQuantity);
        Assert.Equal(500m, vm.Totals.Subtotal);     // visible amount unchanged by the demote
    }

    [Fact]
    public void DemoteLine_ExistingQtyWins_ParentQtyIgnored()
    {
        var (vm, _, customers, _, hstId) = Create();
        var customer = AddCustomer(customers, hstId: hstId);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Quantity = 5;
        vm.Lines[0].UnitPrice = 100;
        vm.Lines[1].Quantity = 2;
        vm.DemoteLineCommand.Execute(vm.Lines[1]);

        Assert.Equal(2, vm.Lines[1].Quantity);       // demoting never overwrites the child's qty
        Assert.Equal(200m, vm.Totals.Subtotal);      // the parent's 5 no longer counts
    }

    [Fact]
    public void DemoteLine_MovesOneLevelAtATime()
    {
        var (vm, _, customers, _, hstId) = Create();
        var customer = AddCustomer(customers, hstId: hstId);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[1].Level = 2;   // line above sits two levels deep
        vm.DemoteLineCommand.Execute(vm.Lines[2]);

        Assert.Equal(1, vm.Lines[2].Level);   // one step right, not a jump to 3
    }

    [Fact]
    public void DemoteLine_RefusedWhenAlreadyDeeperThanLineAbove()
    {
        var (vm, _, customers, _, hstId) = Create();
        var customer = AddCustomer(customers, hstId: hstId);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[1].Level = 1;
        vm.DemoteLineCommand.Execute(vm.Lines[1]);

        Assert.Equal(1, vm.Lines[1].Level);   // already as deep as prev + 1 allows; → does nothing
    }

    [Fact]
    public void LevelChange_RaisesIndentWidthNotification()
    {
        var line = new InvoiceLine();
        var fired = false;
        line.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(InvoiceLine.IndentWidth)) fired = true; };
        line.Level = 2;
        Assert.True(fired);
        Assert.Equal(44, line.IndentWidth);
    }

    [Fact]
    public void QtyRateAndRollup_RaiseDisplayTotalNotification()
    {
        var line = new InvoiceLine();
        var fired = new List<string>();
        line.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(InvoiceLine.DisplayTotal)) fired.Add(e.PropertyName); };
        line.Quantity = 2;
        line.UnitPrice = 85;
        line.ComputedTotal = 170;
        Assert.Equal(3, fired.Count);
        Assert.Equal(170, line.DisplayTotal);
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
    public void AddLine_PrefillCustomerRate()
    {
        var (vm, _, customers, _, _) = Create();
        var customer = AddCustomer(customers);
        customers.Add(customer);
        vm.SelectedCustomer = customer;

        vm.AddLineCommand.Execute(null);

        var line = Assert.Single(vm.Lines);
        Assert.Equal(85m, line.UnitPrice);
        Assert.False(line.IsSummary);
    }

    [Fact]
    public void AddNote_AppendsCommentLine()
    {
        var (vm, _, _, _, _) = Create();

        vm.AddNoteCommand.Execute(null);

        var line = Assert.Single(vm.Lines);
        Assert.Equal(LineKind.Note, line.Kind);
        Assert.Equal("", line.Description);
        Assert.False(line.IsTotalVisible);
    }

    [Fact]
    public void AddSubtotal_AppendsSubtotalLine()
    {
        var (vm, _, _, _, _) = Create();

        vm.AddSubtotalCommand.Execute(null);

        var line = Assert.Single(vm.Lines);
        Assert.Equal(LineKind.Subtotal, line.Kind);
        Assert.Equal("Subtotal", line.Description);
        Assert.True(line.IsSubtotal);
    }

    [Fact]
    public void DetailLine_HidesRowTotal()
    {
        var (vm, _, _, _, _) = Create();

        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.DemoteLineCommand.Execute(vm.Lines[1]);

        Assert.False(vm.Lines[1].IsTotalVisible);
        Assert.True(vm.Lines[0].IsTotalVisible);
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
        Assert.Equal("00001", stored.Number);
        Assert.Contains("00001", vm.StatusMessage);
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
    public async Task Finalize_WithSolidtimeIds_TagsEntriesWithInvoicedNumberAndYear()
    {
        var h = CreateHarness();
        h.Settings.Stored.SolidtimeConnectionType = "api";
        var invoice = CreateDraft(h.Customers, h.Invoices);
        invoice.Lines.Add(new InvoiceLine { Description = "Work", Quantity = 1, UnitPrice = 85, SolidtimeEntryId = "entry-1" });
        h.Invoices.Update(invoice);
        h.Vm.SelectedInvoice = h.Invoices.Get(invoice.Id);

        await h.Vm.FinalizeInvoiceCommand.ExecuteAsync(null);

        var call = Assert.Single(h.Solidtime.TagCalls);
        Assert.Equal(["entry-1"], call.EntryIds);
        Assert.Equal(["invoiced", "00001", "2026"], call.TagNames); // invoice date year
        Assert.Contains("Tagged 1 solidtime entry", h.Vm.StatusMessage);
        Assert.Equal(InvoiceStatus.Finalized, h.Invoices.Get(invoice.Id).Status);
        Assert.True(h.Vm.CanTagEntries); // retry stays available in API mode
    }

    [Fact]
    public async Task Finalize_TaggingFailure_LeavesInvoiceFinalized()
    {
        var h = CreateHarness();
        h.Settings.Stored.SolidtimeConnectionType = "api";
        h.Solidtime.TagError = new InvalidOperationException("500 Internal Server Error");
        var invoice = CreateDraft(h.Customers, h.Invoices);
        invoice.Lines.Add(new InvoiceLine { Quantity = 1, UnitPrice = 85, SolidtimeEntryId = "entry-1" });
        h.Invoices.Update(invoice);
        h.Vm.SelectedInvoice = h.Invoices.Get(invoice.Id);

        await h.Vm.FinalizeInvoiceCommand.ExecuteAsync(null);

        Assert.Equal(InvoiceStatus.Finalized, h.Invoices.Get(invoice.Id).Status); // finalize stands
        Assert.Contains("Finalized as 00001", h.Vm.StatusMessage);
        Assert.Contains("Tagging solidtime failed", h.Vm.StatusMessage);
    }

    [Fact]
    public async Task Finalize_NoSolidtimeIds_NoTagging()
    {
        var h = CreateHarness();
        h.Settings.Stored.SolidtimeConnectionType = "api";
        var invoice = CreateDraft(h.Customers, h.Invoices);
        invoice.Lines.Add(new InvoiceLine { Quantity = 1, UnitPrice = 85 }); // no entry id
        h.Invoices.Update(invoice);
        h.Vm.SelectedInvoice = h.Invoices.Get(invoice.Id);

        await h.Vm.FinalizeInvoiceCommand.ExecuteAsync(null);

        Assert.Empty(h.Solidtime.TagCalls);
        Assert.Equal("Finalized as 00001.", h.Vm.StatusMessage);
    }

    [Fact]
    public async Task Finalize_DatabaseMode_NoTagging()
    {
        var h = CreateHarness(); // default settings: database mode
        var invoice = CreateDraft(h.Customers, h.Invoices);
        invoice.Lines.Add(new InvoiceLine { Quantity = 1, UnitPrice = 85, SolidtimeEntryId = "entry-1" });
        h.Invoices.Update(invoice);
        h.Vm.SelectedInvoice = h.Invoices.Get(invoice.Id);

        await h.Vm.FinalizeInvoiceCommand.ExecuteAsync(null);

        Assert.Empty(h.Solidtime.TagCalls);
        Assert.False(h.Vm.CanTagEntries); // database mode cannot tag
    }

    [Fact]
    public async Task TagEntries_RetryAfterFailure_TagsTheEntries()
    {
        var h = CreateHarness();
        h.Settings.Stored.SolidtimeConnectionType = "api";
        h.Solidtime.TagError = new InvalidOperationException("500 Internal Server Error");
        var invoice = CreateDraft(h.Customers, h.Invoices);
        invoice.Lines.Add(new InvoiceLine { Quantity = 1, UnitPrice = 85, SolidtimeEntryId = "entry-1" });
        h.Invoices.Update(invoice);
        h.Vm.SelectedInvoice = h.Invoices.Get(invoice.Id);
        await h.Vm.FinalizeInvoiceCommand.ExecuteAsync(null);
        Assert.Contains("Tagging solidtime failed", h.Vm.StatusMessage);

        h.Solidtime.TagError = null;
        await h.Vm.TagEntriesCommand.ExecuteAsync(null);

        Assert.Equal(2, h.Solidtime.TagCalls.Count); // the retry re-ran the same call
        Assert.Equal(["entry-1"], h.Solidtime.TagCalls[1].EntryIds);
        Assert.Contains("Tagged 1 solidtime entry", h.Vm.StatusMessage);
    }

    [Fact]
    public void SelectDraft_BlankNumber_SuggestsNextNumber()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        Assert.Equal("", vm.NumberText);
        Assert.Equal("00001", vm.SuggestedNumber);
    }

    [Fact]
    public void SelectDraft_StoredNumber_FillsField()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoice.Number = "2026-042";
        invoices.Update(invoice);
        vm.SelectedInvoice = invoice;

        Assert.Equal("2026-042", vm.NumberText);
    }

    [Fact]
    public void SuggestedExportFileName_NoSelection_IsEmpty()
    {
        var (vm, _, _, _, _) = Create();

        Assert.Equal("", vm.SuggestedExportFileName("pdf"));
    }

    [Fact]
    public void SuggestedExportFileName_DraftWithPresetNumber_AddsPrefixAndDraftSuffix()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoice.Number = "00007";
        invoices.Update(invoice);
        vm.SelectedInvoice = invoice;

        Assert.Equal("Invoice00007-draft.pdf", vm.SuggestedExportFileName("pdf"));
        Assert.Equal("Invoice00007-draft.xlsx", vm.SuggestedExportFileName("xlsx"));
    }

    [Fact]
    public void SuggestedExportFileName_BlankDraft_UsesSuggestedNumberNotRowId()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices); // row id 1
        invoices.NextInvoiceNumber = 3;
        vm.SelectedInvoice = invoice;

        Assert.Equal("Invoice00003-draft.pdf", vm.SuggestedExportFileName("pdf"));
    }

    [Fact]
    public void SuggestedExportFileName_Finalized_UsesFullNumber()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoice.Number = "00042";
        invoices.Update(invoice);
        invoices.Finalize(invoice.Id); // preset number: 00042, counter untouched
        vm.SelectedInvoice = invoices.Get(invoice.Id);

        Assert.Equal("Invoice00042.pdf", vm.SuggestedExportFileName("pdf"));
    }

    [Fact]
    public void Save_TypedNumber_Persists()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;
        vm.NumberText = "  2026-042 ";
        Assert.NotNull(vm.SelectedCustomer);

        vm.SaveCommand.Execute(null);

        Assert.Equal("2026-042", invoices.Get(invoice.Id).Number);
    }

    [Fact]
    public void Save_ShortNumber_IsPaddedToFiveDigits()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;
        vm.NumberText = "42";
        Assert.NotNull(vm.SelectedCustomer);

        vm.SaveCommand.Execute(null);

        Assert.Equal("00042", invoices.Get(invoice.Id).Number);
        Assert.Equal("00042", vm.NumberText);
    }

    [Fact]
    public void Save_BlankNumber_ClearsStored()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoice.Number = "2026-042";
        invoices.Update(invoice);
        vm.SelectedInvoice = invoice;
        vm.NumberText = "";

        vm.SaveCommand.Execute(null);

        Assert.Null(invoices.Get(invoice.Id).Number);
    }

    [Fact]
    public void Finalize_PresetCollision_MessageNamesNumberAndStaysDraft()
    {
        var (vm, invoices, customers, _, _) = Create();
        var first = CreateDraft(customers, invoices);
        invoices.Finalize(first.Id); // takes 00001
        var second = CreateDraft(customers, invoices);
        vm.SelectedInvoice = second;
        vm.NumberText = "00001";
        vm.SaveCommand.Execute(null);

        vm.FinalizeInvoiceCommand.Execute(null);

        Assert.Contains("00001", vm.StatusMessage);
        Assert.True(vm.IsDraft);
        Assert.Equal(InvoiceStatus.Draft, invoices.Get(second.Id).Status);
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
    public void ReopenInvoice_OnFinalized_BackToDraftAndEditable()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoices.Finalize(invoice.Id);
        vm.SelectedInvoice = invoice;

        vm.ReopenInvoiceCommand.Execute(null);

        var stored = invoices.Get(invoice.Id);
        Assert.Equal(InvoiceStatus.Draft, stored.Status);
        Assert.Null(stored.Number);
        Assert.True(vm.IsDraft);
        Assert.Contains("00001", vm.StatusMessage);
        Assert.Contains("retired into this invoice's history", vm.StatusMessage);
    }

    [Fact]
    public void ReopenInvoice_RefusesPaidAndDraft()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.ReopenInvoiceCommand.Execute(null);
        Assert.Equal(InvoiceStatus.Draft, invoices.Get(invoice.Id).Status);

        invoices.Finalize(invoice.Id);
        invoices.MarkPaid(invoice.Id, DateOnly.FromDateTime(DateTime.Today));
        vm.SelectedInvoice = invoice;

        vm.ReopenInvoiceCommand.Execute(null);

        Assert.Equal(InvoiceStatus.Paid, invoices.Get(invoice.Id).Status);
        Assert.NotNull(vm.StatusMessage);
    }

    [Fact]
    public void ReopenInvoice_PopulatesHistoryNote()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoices.Finalize(invoice.Id);
        vm.SelectedInvoice = invoice;
        Assert.False(vm.HasHistory);

        vm.ReopenInvoiceCommand.Execute(null);

        Assert.True(vm.HasHistory);
        Assert.Contains("00001", vm.HistoryNote);
        Assert.DoesNotContain("tags", vm.HistoryNote); // no solidtime reference -> no tag info
    }

    [Fact]
    public void ReopenInvoice_ShowsTags_WhenInvoiceHasSolidtimeEntriesInApiMode()
    {
        var h = CreateHarness();
        h.Settings.Stored.SolidtimeConnectionType = "api";
        var invoice = CreateDraft(h.Customers, h.Invoices);
        invoice.Lines.Add(new InvoiceLine { Description = "Work", Quantity = 1, UnitPrice = 85, SolidtimeEntryId = "entry-1" });
        h.Invoices.Finalize(invoice.Id); // 00001
        h.Vm.SelectedInvoice = invoice;

        h.Vm.ReopenInvoiceCommand.Execute(null);

        Assert.True(h.Vm.HasHistory);
        Assert.Contains("invoiced, 00001, 2026", h.Vm.HistoryNote);
    }

    [Fact]
    public void ReopenInvoice_HidesTags_InDatabaseMode()
    {
        var h = CreateHarness(); // default connection type: db — finalize never tags
        var invoice = CreateDraft(h.Customers, h.Invoices);
        invoice.Lines.Add(new InvoiceLine { Description = "Work", Quantity = 1, UnitPrice = 85, SolidtimeEntryId = "entry-1" });
        h.Invoices.Finalize(invoice.Id); // 00001
        h.Vm.SelectedInvoice = invoice;

        h.Vm.ReopenInvoiceCommand.Execute(null);

        Assert.True(h.Vm.HasHistory);
        Assert.DoesNotContain("tags", h.Vm.HistoryNote);
    }

    [Fact]
    public void HistoryNote_SurvivesVmRebuild_OverSameRepository()
    {
        var h = CreateHarness();
        var invoice = CreateDraft(h.Customers, h.Invoices);
        h.Invoices.Finalize(invoice.Id);

        h.Vm.SelectedInvoice = invoice;
        Assert.False(h.Vm.HasHistory);

        h.Invoices.Reopen(invoice.Id);
        var rebuilt = new InvoiceListViewModel(h.Invoices, h.Customers, h.Profile, h.Taxes, h.Solidtime, h.Settings);
        rebuilt.SelectedInvoice = invoice;

        Assert.True(rebuilt.HasHistory);
        Assert.Contains("00001", rebuilt.HistoryNote);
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

        Assert.Contains("00001", vm.StatusText);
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

    [Fact]
    public void RefreshCustomers_PicksUpAddedCustomerAndKeepsSelection()
    {
        var (vm, _, customers, _, _) = Create();
        var acme = AddCustomer(customers);
        customers.Add(acme);
        vm.SelectedCustomer = acme;
        customers.Add(AddCustomer(customers, "Beta"));

        vm.RefreshCustomers();

        Assert.Equal(2, vm.Customers.Count);
        Assert.Equal(acme.Id, vm.SelectedCustomer!.Id);
    }

    [Fact]
    public void PasteLines_IntoDraft_AddsLinesWithFieldsAndStatus()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        var text = string.Join("\r\n",
            "Oct 30 2026\t4084\tSwiss Connection",
            "Oct 27 2026\t4083\tMaster Clockmakers\t12.00",
            "Oct 31 2026\t4085\t");
        vm.PasteLinesCommand.Execute(text);

        Assert.Null(vm.PendingPaste);
        Assert.Equal(2, vm.Lines.Count);
        Assert.Equal(new DateOnly(2026, 10, 30), vm.Lines[0].Date);
        Assert.Equal("4084", vm.Lines[0].Ref);
        Assert.Equal("Swiss Connection", vm.Lines[0].Description);
        Assert.Equal(1m, vm.Lines[0].Quantity);
        Assert.Equal(0m, vm.Lines[0].UnitPrice);
        Assert.Equal(12.00m, vm.Lines[1].UnitPrice);
        Assert.Equal(12m, vm.Totals!.Subtotal);
        Assert.StartsWith("Pasted 2 lines, skipped 1 row", vm.StatusMessage);
    }

    [Fact]
    public void PasteLines_FinalizedInvoice_Refused()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoice.Status = InvoiceStatus.Finalized;
        vm.SelectedInvoice = invoice;

        vm.PasteLinesCommand.Execute("Oct 30 2026\t4084\tSwiss Connection");

        Assert.Empty(vm.Lines);
        Assert.Equal("Pasting requires a draft.", vm.StatusMessage);
    }

    [Fact]
    public void PasteLines_UnexpectedLayout_OpensPickerThenImportsMapping()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.PasteLinesCommand.Execute("Ref 12\tOct 30 2026\tSwiss Connection\t166.06\textra");
        Assert.NotNull(vm.PendingPaste);
        Assert.Empty(vm.Lines);

        vm.ConfirmPasteMapping(new PasteMapping(Date: 1, Reference: 0, Description: 2, Amount: 3));

        Assert.Null(vm.PendingPaste);
        Assert.Single(vm.Lines);
        Assert.Equal(new DateOnly(2026, 10, 30), vm.Lines[0].Date);
        Assert.Equal("Ref 12", vm.Lines[0].Ref);
        Assert.Equal("Swiss Connection", vm.Lines[0].Description);
        Assert.Equal(166.06m, vm.Lines[0].UnitPrice);
    }

    [Fact]
    public void CancelPaste_ClearsPendingPaste()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.PasteLinesCommand.Execute("a\tb\tc\td\te\tf");
        Assert.NotNull(vm.PendingPaste);

        vm.CancelPaste();
        Assert.Null(vm.PendingPaste);
        Assert.Empty(vm.Lines);
    }

    [Fact]
    public void ClearInvoiceDate_FallsBackToToday()
    {
        var (vm, _, _, _, _) = Create();

        vm.InvoiceDate = null;

        Assert.Equal(DateTime.Today, vm.InvoiceDate);
    }

    [Fact]
    public void PreviewDrop_DirectlyBelowSummary_IndentsToChildDepth()
    {
        var (vm, _, customers, _, _) = Create();
        vm.SelectedCustomer = AddCustomer(customers);
        vm.AddLineCommand.Execute(null); // summary: level 0
        vm.AddLineCommand.Execute(null);
        vm.DemoteLineCommand.Execute(vm.Lines[1]); // child under the summary
        vm.AddLineCommand.Execute(null); // the dragged line

        vm.PreviewDrop(vm.Lines[2], 1); // hovered directly below the summary

        Assert.True(vm.Lines[1].IsDropBefore);
        Assert.Equal(InvoiceLine.IndentFor(1), vm.Lines[1].DropPreviewIndent);
        Assert.False(vm.Lines[0].IsDropBefore || vm.Lines[0].IsDropAfter);
    }

    [Fact]
    public void PreviewDrop_InsideOwnGroup_ShowsNoTarget()
    {
        var (vm, _, customers, _, _) = Create();
        vm.SelectedCustomer = AddCustomer(customers);
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        var child = vm.Lines[1];
        vm.DemoteLineCommand.Execute(child);
        var summary = vm.Lines[0];

        vm.PreviewDrop(summary, 1); // hover between the summary and its own child

        Assert.False(vm.Lines[0].IsDropBefore || vm.Lines[0].IsDropAfter);
        Assert.False(vm.Lines[1].IsDropBefore || vm.Lines[1].IsDropAfter);
        Assert.False(child.IsDropBefore || child.IsDropAfter);
    }

    [Fact]
    public void MoveLine_SummaryToTop_KeepsTotals()
    {
        var (vm, _, customers, _, _) = Create();
        vm.SelectedCustomer = AddCustomer(customers);
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Quantity = 1;
        vm.Lines[0].UnitPrice = 100;
        vm.AddLineCommand.Execute(null);
        vm.Lines[1].Quantity = 1;
        vm.Lines[1].UnitPrice = 50;
        vm.AddLineCommand.Execute(null); // future summary, appended at the bottom
        var summary = vm.Lines[2];
        var totalBefore = vm.Totals!.Subtotal;

        vm.MoveLine(summary, 0);

        Assert.Equal(0, vm.Lines.IndexOf(summary));
        Assert.Equal(0, summary.Level);
        Assert.Equal(totalBefore, vm.Totals.Subtotal);
    }

    [Fact]
    public void MoveLine_DirectlyBelowSummary_JoinsItsRollup()
    {
        var (vm, _, customers, _, _) = Create();
        vm.SelectedCustomer = AddCustomer(customers);
        vm.AddLineCommand.Execute(null); // summary: rate 10, takes the child's quantity on demote
        vm.Lines[0].UnitPrice = 10;
        vm.Lines[0].Quantity = 5;
        vm.AddLineCommand.Execute(null);
        vm.DemoteLineCommand.Execute(vm.Lines[1]);
        vm.AddLineCommand.Execute(null); // free main line, quantity 1 at customer rate
        vm.Lines[2].Quantity = 1;
        var loose = vm.Lines[2];

        vm.MoveLine(loose, 1); // directly below the summary, before its child

        Assert.Equal([vm.Lines[0], loose, vm.Lines[2]], vm.Lines);
        Assert.Equal(1, loose.Level);
        Assert.True(vm.Lines[0].IsSummary);
        // Summary rolls up both children: (5 + 1) x rate 10.
        Assert.Equal(60m, vm.Lines[0].ComputedTotal);
    }

    [Fact]
    public void MoveLine_BetweenSiblings_StaysSibling()
    {
        var (vm, _, customers, _, _) = Create();
        vm.SelectedCustomer = AddCustomer(customers);
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.DemoteLineCommand.Execute(vm.Lines[1]);
        vm.DemoteLineCommand.Execute(vm.Lines[2]);
        var totalBefore = vm.Totals!.Subtotal;

        vm.MoveLine(vm.Lines[2], 1); // below the summary, before the first child

        Assert.Equal(1, vm.Lines[2].Level);
        Assert.Equal(totalBefore, vm.Totals.Subtotal);
    }

    [Fact]
    public void MoveLine_AtTop_BecomesTopLevel()
    {
        var (vm, _, customers, _, _) = Create();
        vm.SelectedCustomer = AddCustomer(customers);
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.DemoteLineCommand.Execute(vm.Lines[1]);
        var child = vm.Lines[1];

        vm.MoveLine(child, 0);

        Assert.Equal(0, vm.Lines.IndexOf(child));
        Assert.Equal(0, child.Level);
    }

    [Fact]
    public void MoveLine_SummaryGroup_MovesIntactWithTotalPreserved()
    {
        var (vm, _, customers, _, _) = Create();
        vm.SelectedCustomer = AddCustomer(customers);
        vm.AddLineCommand.Execute(null); // summary: rate 10
        vm.Lines[0].UnitPrice = 10;
        vm.Lines[0].Quantity = 5;
        vm.AddLineCommand.Execute(null);
        vm.DemoteLineCommand.Execute(vm.Lines[1]); // child: quantity transferred, 5 x 10
        vm.AddLineCommand.Execute(null); // main line after the group
        var summary = vm.Lines[0];
        var child = vm.Lines[1];
        var totalBefore = vm.Totals!.Subtotal;
        var computedBefore = summary.ComputedTotal;

        vm.MoveLine(summary, vm.Lines.Count); // drop past the last line

        Assert.Equal([vm.Lines[0], summary, child], vm.Lines);
        Assert.True(summary.IsSummary);
        Assert.Equal(1, child.Level);
        Assert.Equal(computedBefore, summary.ComputedTotal);
        Assert.Equal(totalBefore, vm.Totals.Subtotal);
    }

    [Fact]
    public void MoveLine_FinalizedInvoice_NoOp()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        invoice.Lines.Add(new InvoiceLine { Quantity = 1, UnitPrice = 10m });
        invoice.Lines.Add(new InvoiceLine { Quantity = 2, UnitPrice = 10m });
        invoice.Status = InvoiceStatus.Finalized;
        vm.SelectedInvoice = invoice;
        var orderBefore = vm.Lines.ToList();

        vm.MoveLine(vm.Lines[1], 0);

        Assert.Equal(orderBefore, vm.Lines);
    }

    [Fact]
    public void FieldEdits_MarkInvoiceDirty()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;
        Assert.False(vm.IsDirty); // load leaves the editor clean

        vm.Notes = "edited";
        Assert.True(vm.IsDirty);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice; // reload clears
        Assert.False(vm.IsDirty);

        vm.NumberText = "00042";
        Assert.True(vm.IsDirty);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        Assert.False(vm.IsDirty);

        vm.InvoiceDate = new DateTime(2026, 1, 1);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void SelectingCustomer_MarksInvoiceDirty()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        var other = AddCustomer(customers, "Beta");
        customers.Add(other);
        vm.SelectedInvoice = invoice;

        vm.SelectedCustomer = vm.Customers.First(c => c.Id == other.Id);

        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void LineEdits_MarkInvoiceDirty()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.AddLineCommand.Execute(null);
        Assert.True(vm.IsDirty);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        vm.Lines[0].Quantity = 2;
        Assert.True(vm.IsDirty);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        vm.AddNoteCommand.Execute(null);
        vm.AddSubtotalCommand.Execute(null);
        Assert.True(vm.IsDirty);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        vm.RemoveLineCommand.Execute(vm.Lines[0]);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void MoveLine_AndImport_MarkInvoiceDirty()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        vm.MoveLine(vm.Lines[1], 0);
        Assert.True(vm.IsDirty);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        vm.AddImportedLines([new InvoiceLine { Quantity = 1, UnitPrice = 10m }]);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void PromoteDemote_MarkInvoiceDirty()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;
        vm.AddLineCommand.Execute(null);
        vm.AddLineCommand.Execute(null);
        vm.Lines[0].Quantity = 1; // make line 0 a summary owner for demote

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        vm.DemoteLineCommand.Execute(vm.Lines[1]);
        Assert.True(vm.IsDirty);

        vm.SelectedInvoice = null;
        vm.SelectedInvoice = invoice;
        vm.PromoteLineCommand.Execute(vm.Lines[1]);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public void Save_ClearsDirtyAndReloadingKeepsItClean()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.Notes = "saved note";
        Assert.True(vm.IsDirty);

        vm.SaveCommand.Execute(null);

        Assert.False(vm.IsDirty);
        Assert.Equal("saved note", invoices.Get(invoice.Id).Notes);
    }

    [Fact]
    public void TrySave_ReturnsTrueAndFalseWithMessage()
    {
        var (vm, invoices, customers, _, _) = Create();
        var invoice = CreateDraft(customers, invoices);
        vm.SelectedInvoice = invoice;

        vm.Notes = "note";
        Assert.True(vm.TrySave());
        Assert.False(vm.IsDirty);

        vm.SelectedInvoice = null; // new draft, no customer chosen yet
        Assert.False(vm.TrySave());
        Assert.Equal("Choose a customer.", vm.StatusMessage);
    }
}
