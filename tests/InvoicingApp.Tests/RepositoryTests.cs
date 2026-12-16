using InvoicingApp.Core;
using InvoicingApp.Data;
using Microsoft.Data.Sqlite;

namespace InvoicingApp.Tests;

public sealed class RepositoryTests : IDisposable
{
    private readonly SqliteDatabase _db = new(SqliteDatabaseTests.TempDbPath());

    private SqliteBusinessProfileRepository Profile => new(_db);
    private SqliteCustomerRepository Customers => new(_db);
    private SqliteInvoiceRepository Invoices => new(_db);
    private SqliteSettingsRepository Settings => new(_db);
    private SqliteTaxRepository Taxes => new(_db);

    private Customer NewCustomer(string name, decimal rate = 85m, params int[] taxIds)
    {
        var customer = new Customer { Name = name, HourlyRate = rate, TaxIds = taxIds.ToList() };
        Customers.Add(customer);
        return customer;
    }

    private TaxDefinition NewTax(string name, decimal rate, string registration = "")
    {
        var tax = new TaxDefinition { Name = name, Rate = rate, Registration = registration };
        Taxes.Add(tax);
        return tax;
    }

    private Invoice NewDraft(int customerId, params (string, decimal, decimal)[] lines)
    {
        var invoice = new Invoice
        {
            CustomerId = customerId,
            InvoiceDate = new DateOnly(2026, 11, 27),
            Lines = lines.Select(l => new InvoiceLine { Description = l.Item1, Quantity = l.Item2, UnitPrice = l.Item3 }).ToList(),
        };
        Invoices.Add(invoice);
        return invoice;
    }

    [Fact]
    public void Profile_RoundTrips()
    {
        Profile.Save(new BusinessProfile { Name = "JonCo", Address = "1 Main St", Email = "jon@jonco.dev", Phone = "555-1234", PaymentTermsList = ["Due on receipt", "Net 30"] });
        var loaded = Profile.Get();
        Assert.Equal("JonCo", loaded.Name);
        Assert.Equal(["Due on receipt", "Net 30"], loaded.PaymentTermsList);
    }

    [Fact]
    public void Line_SolidtimeEntryId_RoundTrips()
    {
        // Migration 015: imported lines keep their solidtime entry id across save/reload,
        // through both the single-invoice and the all-invoices read paths.
        var customerId = NewCustomer("Acme").Id;
        var invoice = NewDraft(customerId, ("Work", 1, 10));
        invoice.Lines[0].SolidtimeEntryId = "entry-42";
        Invoices.Update(invoice);

        Assert.Equal("entry-42", Invoices.Get(invoice.Id).Lines.Single().SolidtimeEntryId);
        Assert.Equal("entry-42", Invoices.GetAll().Single().Lines.Single().SolidtimeEntryId);
    }

    [Fact]
    public void Tax_RegistrationLabelAndAlwaysShow_RoundTrip()
    {
        var tax = new TaxDefinition { Name = "HST", Rate = 0.13m, Registration = "RT0001", RegistrationLabel = "GST/HST", AlwaysShowOnInvoice = true };
        Taxes.Add(tax);

        var loaded = Taxes.GetAll().Single();
        Assert.Equal("GST/HST", loaded.RegistrationLabel);
        Assert.True(loaded.AlwaysShowOnInvoice);

        loaded.AlwaysShowOnInvoice = false;
        Taxes.Update(loaded);
        Assert.False(Taxes.GetAll().Single().AlwaysShowOnInvoice);
    }

    [Fact]
    public void Customer_Crud()
    {
        var hst = NewTax("HST", 0.13m);
        var customer = NewCustomer("Acme", taxIds: hst.Id);
        customer.Email = "ap@acme.com";
        Customers.Update(customer);

        var loaded = Customers.Get(customer.Id)!;
        Assert.Equal("ap@acme.com", loaded.Email);
        Assert.Equal([hst.Id], loaded.TaxIds);
        Assert.Equal(85m, loaded.HourlyRate);
        Assert.Equal("Due on receipt", loaded.PaymentTerms);
        Assert.True(loaded.IsActive);
    }

    [Fact]
    public void Customer_PaymentTermsRoundTrip()
    {
        var customer = NewCustomer("Acme");
        customer.PaymentTerms = "Net 45";
        Customers.Update(customer);
        Assert.Equal("Net 45", Customers.Get(customer.Id)!.PaymentTerms);
    }

    [Fact]
    public void Customer_ProvinceRoundTrip()
    {
        var customer = NewCustomer("Acme");
        customer.Province = "BC";
        Customers.Update(customer);
        Assert.Equal("BC", Customers.Get(customer.Id)!.Province);
    }

    [Fact]
    public void Customer_RoundingRoundTrip()
    {
        var customer = NewCustomer("Acme");
        customer.RoundingIncrementMinutes = 30;
        customer.RoundingDirection = RoundingDirection.Nearest;
        Customers.Update(customer);
        var loaded = Customers.Get(customer.Id)!;
        Assert.Equal(30, loaded.RoundingIncrementMinutes);
        Assert.Equal(RoundingDirection.Nearest, loaded.RoundingDirection);
    }

    [Fact]
    public void Settings_SolidtimeApiRoundTrip()
    {
        var settings = Settings.Get();
        settings.SolidtimeConnectionType = "api";
        settings.SolidtimeApiEndpoint = "https://app.solidtime.io";
        settings.SolidtimeAuthMode = "oauth";
        settings.SolidtimeApiToken = "personal-token";
        settings.SolidtimeOAuthClientId = "client-9";
        settings.SolidtimeOAuthAccessToken = "access";
        settings.SolidtimeOAuthRefreshToken = "refresh";
        settings.SolidtimeOAuthExpiresAt = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        settings.SolidtimeApiOrganizationId = "org-1";

        Settings.Save(settings);
        var loaded = Settings.Get();
        Assert.Equal("api", loaded.SolidtimeConnectionType);
        Assert.Equal("https://app.solidtime.io", loaded.SolidtimeApiEndpoint);
        Assert.Equal("oauth", loaded.SolidtimeAuthMode);
        Assert.Equal("personal-token", loaded.SolidtimeApiToken);
        Assert.Equal("client-9", loaded.SolidtimeOAuthClientId);
        Assert.Equal("access", loaded.SolidtimeOAuthAccessToken);
        Assert.Equal("refresh", loaded.SolidtimeOAuthRefreshToken);
        Assert.Equal(settings.SolidtimeOAuthExpiresAt, loaded.SolidtimeOAuthExpiresAt);
        Assert.Equal("org-1", loaded.SolidtimeApiOrganizationId);
    }

    [Fact]
    public void Tax_ProvincesRoundTrip()
    {
        var tax = NewTax("PST", 0.07m);
        tax.Provinces = "AB, BC";
        Taxes.Update(tax);
        Assert.Equal("AB, BC", Taxes.GetAll().Single(t => t.Id == tax.Id).Provinces);
    }

    [Fact]
    public void Customer_TaxUpdateReplacesSelection()
    {
        var gst = NewTax("GST", 0.05m);
        var pst = NewTax("PST", 0.07m);
        var customer = NewCustomer("Acme", taxIds: gst.Id);
        customer.TaxIds = [gst.Id, pst.Id];
        Customers.Update(customer);
        Assert.Equal([gst.Id, pst.Id], Customers.Get(customer.Id)!.TaxIds);
    }

    [Fact]
    public void CustomerDeactivate_ExcludedFromActiveList()
    {
        var customer = NewCustomer("Acme");
        customer.IsActive = false;
        Customers.Update(customer);
        Assert.Empty(Customers.GetAll(activeOnly: true));
        Assert.Single(Customers.GetAll());
    }

    [Fact]
    public void CustomerDelete_RefusedWhenReferenced()
    {
        var customer = NewCustomer("Acme");
        NewDraft(customer.Id);

        Assert.True(Customers.IsReferenced(customer.Id));
        Assert.Throws<InvalidOperationException>(() => Customers.Delete(customer.Id));
    }

    [Fact]
    public void CustomerDelete_AllowedWhenUnreferenced()
    {
        var customer = NewCustomer("Acme");
        Customers.Delete(customer.Id);
        Assert.Null(Customers.Get(customer.Id));
    }

    [Fact]
    public void TaxDelete_RefusedWhileReferencedByCustomer()
    {
        var tax = NewTax("HST", 0.13m);
        NewCustomer("Acme", taxIds: tax.Id);

        Assert.True(Taxes.IsReferenced(tax.Id));
        Assert.Throws<InvalidOperationException>(() => Taxes.Delete(tax.Id));
    }

    [Fact]
    public void TaxDelete_RefusedWhileReferencedByInvoiceSnapshot()
    {
        // Snapshots store name+rate, not the id; the guard must catch that too.
        var tax = NewTax("HST", 0.13m, "RT0001");
        var customer = NewCustomer("Acme", taxIds: tax.Id);
        var invoice = NewDraft(customer.Id, ("Dev", 10m, 85m));
        Invoices.Finalize(invoice.Id);

        Assert.True(Taxes.IsReferenced(tax.Id));
        Assert.Throws<InvalidOperationException>(() => Taxes.Delete(tax.Id));
    }

    [Fact]
    public void TaxDelete_AllowedWhenUnreferenced()
    {
        var tax = NewTax("HST", 0.13m);
        Taxes.Delete(tax.Id);
        Assert.Empty(Taxes.GetAll());
    }

    [Fact]
    public void Invoice_RoundTripsWithLines()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("Dev work", 3m, 85m), ("Review", 1.5m, 90m));
        invoice.Lines[1].Level = 1;  // child of the first line
        Invoices.Update(invoice);
        var loaded = Invoices.Get(invoice.Id)!;

        Assert.Equal(InvoiceStatus.Draft, loaded.Status);
        Assert.Equal(2, loaded.Lines.Count);
        Assert.Equal(3m, loaded.Lines[0].Quantity);
        Assert.Equal(85m, loaded.Lines[0].UnitPrice);
        Assert.Equal(0, loaded.Lines[0].Level);
        Assert.Equal(1, loaded.Lines[1].Level);
        Assert.Empty(loaded.Taxes);
    }

    [Fact]
    public void GetAll_LoadsLines()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("A", 1m, 10m), ("B", 2m, 20m));

        var all = Invoices.GetAll();
        var loaded = all.Single(i => i.Id == invoice.Id);
        Assert.Equal(2, loaded.Lines.Count);
        Assert.Equal("A", loaded.Lines[0].Description);
    }

    [Fact]
    public void Invoice_RoundTripsLineDateAndRef()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("Work", 1m, 10m));
        invoice.Lines[0].Date = new DateOnly(2026, 10, 30);
        invoice.Lines[0].Ref = "4084";
        invoice.Lines.Add(new InvoiceLine { Description = "No date" });
        Invoices.Update(invoice);

        var loaded = Invoices.Get(invoice.Id)!;
        Assert.Equal(new DateOnly(2026, 10, 30), loaded.Lines[0].Date);
        Assert.Equal("4084", loaded.Lines[0].Ref);
        Assert.Null(loaded.Lines[1].Date);
        Assert.Equal("", loaded.Lines[1].Ref);
    }

    [Fact]
    public void Invoice_LinesRoundTrip_ThroughGetAll()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("Work", 1m, 10m));
        invoice.Lines[0].Date = new DateOnly(2026, 10, 27);
        invoice.Lines[0].Ref = "4083";
        Invoices.Update(invoice);

        var loaded = Invoices.GetAll().Single(i => i.Id == invoice.Id);
        Assert.Equal(new DateOnly(2026, 10, 27), loaded.Lines[0].Date);
        Assert.Equal("4083", loaded.Lines[0].Ref);
    }

    [Fact]
    public void Invoice_RoundTripsLineKinds()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("Work", 1m, 10m));
        invoice.Lines.Add(new InvoiceLine { Kind = LineKind.Note, Description = "Thanks!" });
        invoice.Lines.Add(new InvoiceLine { Kind = LineKind.Subtotal, Description = "So far" });
        Invoices.Update(invoice);

        var loaded = Invoices.Get(invoice.Id)!;
        Assert.Equal(3, loaded.Lines.Count);
        Assert.Equal(LineKind.Normal, loaded.Lines[0].Kind);
        Assert.Equal(LineKind.Note, loaded.Lines[1].Kind);
        Assert.Equal("Thanks!", loaded.Lines[1].Description);
        Assert.Equal(LineKind.Subtotal, loaded.Lines[2].Kind);
        Assert.Equal("So far", loaded.Lines[2].Description);
    }

    [Fact]
    public void InvoiceUpdate_ReplacesLines()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("A", 1m, 10m));
        invoice.Notes = "updated";
        invoice.Lines = [new InvoiceLine { Description = "B", Quantity = 2m, UnitPrice = 20m }];
        Invoices.Update(invoice);

        var loaded = Invoices.Get(invoice.Id)!;
        Assert.Equal("updated", loaded.Notes);
        Assert.Single(loaded.Lines);
        Assert.Equal("B", loaded.Lines[0].Description);
    }

    [Fact]
    public void UpdateDraft_PersistsNumber()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("A", 1m, 10m));
        invoice.Number = "2026-042";
        Invoices.Update(invoice);
        Assert.Equal("2026-042", Invoices.Get(invoice.Id)!.Number);

        invoice.Number = null;
        Invoices.Update(invoice);
        Assert.Null(Invoices.Get(invoice.Id)!.Number);
    }

    [Fact]
    public void DeleteDraft_RemovesInvoiceAndLines()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("A", 1m, 10m));
        Invoices.Delete(invoice.Id);
        Assert.Null(Invoices.Get(invoice.Id));
    }

    [Fact]
    public void DeleteFinalized_Refused()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("A", 1m, 10m));
        Invoices.Finalize(invoice.Id);
        Assert.Throws<InvalidOperationException>(() => Invoices.Delete(invoice.Id));
    }

    [Fact]
    public void UpdateFinalized_Refused()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("A", 1m, 10m));
        Invoices.Finalize(invoice.Id);
        Assert.Throws<InvalidOperationException>(() => Invoices.Update(invoice));
    }

    [Fact]
    public void SuggestedInvoiceNumber_MatchesNextFinalizeAssignment()
    {
        var customer = NewCustomer("Acme");
        Settings.SetNextInvoiceNumber(1042);
        var invoice = NewDraft(customer.Id);

        var suggestion = Invoices.SuggestedInvoiceNumber();
        Assert.Equal("01042", suggestion);
        Assert.Equal(suggestion, Invoices.Finalize(invoice.Id));
    }

    [Fact]
    public void Finalize_AssignsSequentialNumbers()
    {
        var customer = NewCustomer("Acme");
        var first = NewDraft(customer.Id);
        var second = NewDraft(customer.Id);

        Assert.Equal("00001", Invoices.Finalize(first.Id));
        Assert.Equal("00002", Invoices.Finalize(second.Id));
        Assert.Equal(3, Settings.Get().NextInvoiceNumber);
    }

    [Fact]
    public void Finalize_ContinuesSeededSeries()
    {
        var customer = NewCustomer("Acme");
        Settings.SetNextInvoiceNumber(1042);

        var invoice = NewDraft(customer.Id);
        Assert.Equal("01042", Invoices.Finalize(invoice.Id));
        Assert.Equal(1043, Settings.Get().NextInvoiceNumber);
    }

    [Fact]
    public void Finalize_RefusesNumberCollision()
    {
        var customer = NewCustomer("Acme");
        var first = NewDraft(customer.Id);
        var second = NewDraft(customer.Id);
        Invoices.Finalize(first.Id);

        Settings.SetNextInvoiceNumber(1); // rewind onto the used number

        Assert.Throws<InvalidOperationException>(() => Invoices.Finalize(second.Id));
        Assert.Equal(InvoiceStatus.Draft, Invoices.Get(second.Id)!.Status);
    }

    [Fact]
    public void Finalize_PresetNumber_StoredAsIsAndCounterUnchanged()
    {
        var customer = NewCustomer("Acme");
        Settings.SetNextInvoiceNumber(1042);
        var invoice = NewDraft(customer.Id);
        invoice.Number = "2026-042";
        Invoices.Update(invoice);

        Assert.Equal("2026-042", Invoices.Finalize(invoice.Id));
        Assert.Equal(1042, Settings.Get().NextInvoiceNumber);
        Assert.Equal("01042", Invoices.SuggestedInvoiceNumber());
    }

    [Fact]
    public void Finalize_ShortPresetNumber_IsPadded()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id);
        invoice.Number = "42";
        Invoices.Update(invoice);

        Assert.Equal("00042", Invoices.Finalize(invoice.Id));
        Assert.Equal(1, Settings.Get().NextInvoiceNumber); // counter untouched by presets
    }

    [Fact]
    public void Finalize_PresetNumberCollision_RefusedStaysDraft()
    {
        var customer = NewCustomer("Acme");
        var first = NewDraft(customer.Id);
        Invoices.Finalize(first.Id); // Invoice00001

        var second = NewDraft(customer.Id);
        second.Number = "00001";
        Invoices.Update(second);

        var ex = Assert.Throws<InvalidOperationException>(() => Invoices.Finalize(second.Id));
        Assert.Contains("00001", ex.Message);
        var reloaded = Invoices.Get(second.Id)!;
        Assert.Equal(InvoiceStatus.Draft, reloaded.Status);
        Assert.Equal("00001", reloaded.Number); // refused finalize changed nothing
        Assert.Equal(2, Settings.Get().NextInvoiceNumber);
    }

    [Fact]
    public void Finalize_PresetNumberHeldByPaidInvoice_Refused()
    {
        var customer = NewCustomer("Acme");
        var first = NewDraft(customer.Id);
        Invoices.Finalize(first.Id); // 00001
        Invoices.MarkPaid(first.Id, DateOnly.FromDateTime(DateTime.Today));

        var second = NewDraft(customer.Id);
        second.Number = "00001";
        Invoices.Update(second);

        Assert.Throws<InvalidOperationException>(() => Invoices.Finalize(second.Id));
        Assert.Equal(InvoiceStatus.Draft, Invoices.Get(second.Id)!.Status);
    }

    [Fact]
    public void Finalize_RetiredNumber_CanBeReassigned()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id);
        Invoices.Finalize(invoice.Id); // 00001
        Invoices.Reopen(invoice.Id); // 00001 retired into history

        var second = NewDraft(customer.Id);
        second.Number = "00001";
        Invoices.Update(second);

        Assert.Equal("00001", Invoices.Finalize(second.Id)); // reassignment is allowed
    }

    [Fact]
    public void Finalize_SnapshotsSelectedTaxes()
    {
        var hst = NewTax("HST", 0.13m, "RT0001");
        var customer = NewCustomer("Acme", taxIds: hst.Id);
        var invoice = NewDraft(customer.Id, ("Dev", 10m, 85m));
        Invoices.Finalize(invoice.Id);

        // Customer later switches taxes; the snapshot must not move.
        customer.TaxIds = [];
        Customers.Update(customer);

        var stored = Invoices.Get(invoice.Id)!;
        var tax = Assert.Single(stored.Taxes);
        Assert.Equal("HST", tax.Name);
        Assert.Equal(0.13m, tax.Rate);
        Assert.Equal("RT0001", tax.Registration);
        Assert.Equal("00001", stored.Number);
    }

    [Fact]
    public void Finalize_RenameAfterFinalize_KeepsSnapshottedName()
    {
        var tax = NewTax("HST", 0.13m, "RT0001");
        var customer = NewCustomer("Acme", taxIds: tax.Id);
        var invoice = NewDraft(customer.Id, ("Dev", 10m, 85m));
        Invoices.Finalize(invoice.Id);

        Taxes.Update(new TaxDefinition { Id = tax.Id, Name = "Harmonized", Rate = tax.Rate, Registration = tax.Registration });

        var stored = Invoices.Get(invoice.Id)!;
        Assert.Equal("HST", Assert.Single(stored.Taxes).Name);
    }

    [Fact]
    public void Reopen_FinalizedBackToDraftWithSnapshotCleared()
    {
        var tax = NewTax("HST", 0.13m, "RT0001");
        var customer = NewCustomer("Acme", taxIds: tax.Id);
        var invoice = NewDraft(customer.Id, ("Dev", 10m, 85m));
        Invoices.Finalize(invoice.Id);

        Invoices.Reopen(invoice.Id);

        var stored = Invoices.Get(invoice.Id)!;
        Assert.Equal(InvoiceStatus.Draft, stored.Status);
        Assert.Null(stored.Number);
        Assert.Empty(stored.Taxes);

        var number = Invoices.Finalize(invoice.Id);
        Assert.Equal("00002", number); // next number, not the released one
    }

    [Fact]
    public void Reopen_RefusesDraftAndPaid()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id);

        Assert.Throws<InvalidOperationException>(() => Invoices.Reopen(invoice.Id));

        Invoices.Finalize(invoice.Id);
        Invoices.MarkPaid(invoice.Id, new DateOnly(2026, 12, 1));

        Assert.Throws<InvalidOperationException>(() => Invoices.Reopen(invoice.Id));
        Assert.Equal(InvoiceStatus.Paid, Invoices.Get(invoice.Id)!.Status);
    }

    [Fact]
    public void Reopen_RecordsRetiredNumberWithTagsAndDate()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("Work", 1, 10));
        invoice.Lines[0].SolidtimeEntryId = "entry-1";
        Invoices.Update(invoice);
        Invoices.Finalize(invoice.Id); // 00001

        Invoices.Reopen(invoice.Id);

        var entry = Assert.Single(Invoices.GetHistory(invoice.Id));
        Assert.Equal("00001", entry.Number);
        Assert.Equal("invoiced,00001,2026", entry.Tags);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today), entry.RetiredAt);
    }

    [Fact]
    public void Reopen_WithoutSolidtimeEntries_RecordsNoTags()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id, ("Dev", 10m, 85m));
        Invoices.Finalize(invoice.Id); // 00001

        Invoices.Reopen(invoice.Id);

        var entry = Assert.Single(Invoices.GetHistory(invoice.Id));
        Assert.Equal("00001", entry.Number);
        Assert.Equal("", entry.Tags);
    }

    [Fact]
    public void History_SurvivesReload_Accumulates_AndDeletedWithInvoice()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id);
        Invoices.Finalize(invoice.Id); // 00001
        Invoices.Reopen(invoice.Id);
        Invoices.Finalize(invoice.Id); // 00002
        Invoices.Reopen(invoice.Id);

        // A fresh repository over the same database file sees the persisted history.
        var reopened = new SqliteInvoiceRepository(_db);
        Assert.Equal(["00001", "00002"], reopened.GetHistory(invoice.Id).Select(h => h.Number));

        reopened.Delete(invoice.Id);
        Assert.Empty(reopened.GetHistory(invoice.Id));
    }

    [Fact]
    public void MarkPaid_RequiresFinalizedAndRecordsDate()
    {
        var customer = NewCustomer("Acme");
        var invoice = NewDraft(customer.Id);

        Assert.Throws<InvalidOperationException>(() => Invoices.MarkPaid(invoice.Id, new DateOnly(2026, 12, 1)));

        Invoices.Finalize(invoice.Id);
        Invoices.MarkPaid(invoice.Id, new DateOnly(2026, 12, 1));

        var stored = Invoices.Get(invoice.Id)!;
        Assert.Equal(InvoiceStatus.Paid, stored.Status);
        Assert.Equal(new DateOnly(2026, 12, 1), stored.PaymentDate);
    }

    [Fact]
    public void Settings_RoundTrip()
    {
        // The counter is owned by finalization; seed it through its own path, not Save.
        Settings.SetNextInvoiceNumber(42);
        var settings = Settings.Get();
        settings.SolidtimeHost = "localhost";
        settings.SolidtimePort = 5433;
        settings.SolidtimeDatabase = "solidtime";
        settings.SolidtimeUser = "me";
        settings.SolidtimePassword = "secret";
        settings.SolidtimeScript = "SELECT 1";
        settings.InvoiceTheme = "Elegant Boutique";
        Settings.Save(settings);

        var loaded = Settings.Get();
        Assert.Equal(42, loaded.NextInvoiceNumber);
        Assert.Equal("localhost", loaded.SolidtimeHost);
        Assert.Equal("SELECT 1", loaded.SolidtimeScript);
        Assert.Equal("Elegant Boutique", loaded.InvoiceTheme);
    }

    [Fact]
    public void Migration_FromTaxTreatments_ConvertsOldData()
    {
        // Hand-build a v2 database (migrations 001+002 applied, old tax columns present).
        var path = SqliteDatabaseTests.TempDbPath();
        using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            connection.Open();
            foreach (var sql in OldSchema)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }
        }

        // Opening the database applies migration 003 and converts everything.
        var db = new SqliteDatabase(path);
        var taxes = new SqliteTaxRepository(db);
        var customers = new SqliteCustomerRepository(db);
        var invoices = new SqliteInvoiceRepository(db);

        var seeded = taxes.GetAll().OrderBy(t => t.Name).ToList();
        Assert.Equal("GST", seeded[0].Name);
        Assert.Equal(0.05m, seeded[0].Rate);
        Assert.Equal("RT0002", seeded[0].Registration); // carried from the profile
        Assert.Equal("HST", seeded[1].Name);
        Assert.Equal(0.13m, seeded[1].Rate);
        Assert.Equal("RT0001", seeded[1].Registration);
        Assert.Equal("PST", seeded[2].Name);
        Assert.Equal(0.07m, seeded[2].Rate);
        Assert.Equal("RT0003", seeded[2].Registration);

        var acme = customers.GetAll().Single(c => c.Name == "Acme");
        var hstId = seeded.Single(t => t.Name == "HST").Id;
        Assert.Equal([hstId], acme.TaxIds);

        var bc = customers.GetAll().Single(c => c.Name == "BC Ltd");
        Assert.Equal(2, bc.TaxIds.Count);
        Assert.Contains(seeded.Single(t => t.Name == "GST").Id, bc.TaxIds);
        Assert.Contains(seeded.Single(t => t.Name == "PST").Id, bc.TaxIds);

        // The already-finalized invoice keeps its taxes as snapshot rows.
        var stored = invoices.GetAll().Single();
        var snapshot = Assert.Single(stored.Taxes);
        Assert.Equal("HST", snapshot.Name);
        Assert.Equal(0.13m, snapshot.Rate);
        Assert.Equal("RT0001", snapshot.Registration);

        try { File.Delete(path); } catch { }
    }

    [Fact]
    public void Migration_FromTaxTreatments_AddsSolidtimeApiAndRoundingColumns()
    {
        // A pre-API database (migrations 001+002 applied) gains the API settings and
        // customer rounding columns with defaults, so existing installs behave identically.
        var path = SqliteDatabaseTests.TempDbPath();
        using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            connection.Open();
            foreach (var sql in OldSchema)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }
        }

        var db = new SqliteDatabase(path);
        var settings = new SqliteSettingsRepository(db).Get();
        Assert.Equal("db", settings.SolidtimeConnectionType);
        Assert.Equal("token", settings.SolidtimeAuthMode);
        Assert.Equal("", settings.SolidtimeApiEndpoint);
        Assert.Equal(default, settings.SolidtimeOAuthExpiresAt);

        var acme = new SqliteCustomerRepository(db).GetAll().Single(c => c.Name == "Acme");
        Assert.Equal(15, acme.RoundingIncrementMinutes);
        Assert.Equal(RoundingDirection.Up, acme.RoundingDirection);

        try { File.Delete(path); } catch { }
    }

    private const string SchemaV1 = """
        CREATE TABLE business_profile (
            id            INTEGER PRIMARY KEY CHECK (id = 1),
            name          TEXT NOT NULL DEFAULT '',
            address       TEXT NOT NULL DEFAULT '',
            email         TEXT NOT NULL DEFAULT '',
            phone         TEXT NOT NULL DEFAULT '',
            payment_terms TEXT NOT NULL DEFAULT ''
        );
        INSERT INTO business_profile (id) VALUES (1);
        CREATE TABLE customers (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            name        TEXT NOT NULL,
            address     TEXT NOT NULL DEFAULT '',
            email       TEXT NOT NULL DEFAULT '',
            hourly_rate TEXT NOT NULL DEFAULT '0',
            tax_kind    TEXT NOT NULL DEFAULT 'hst' CHECK (tax_kind IN ('hst', 'gstpst')),
            tax_rate1   TEXT NOT NULL DEFAULT '0',
            tax_rate2   TEXT NOT NULL DEFAULT '0',
            is_active   INTEGER NOT NULL DEFAULT 1
        );
        CREATE TABLE invoices (
            id           INTEGER PRIMARY KEY AUTOINCREMENT,
            customer_id  INTEGER NOT NULL REFERENCES customers (id),
            invoice_date TEXT NOT NULL,
            notes        TEXT NOT NULL DEFAULT '',
            status       TEXT NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'finalized', 'paid')),
            number       TEXT,
            payment_date TEXT,
            tax_kind     TEXT,
            tax_rate1    TEXT,
            tax_rate2    TEXT
        );
        CREATE UNIQUE INDEX ix_invoices_number ON invoices (number) WHERE number IS NOT NULL;
        CREATE TABLE invoice_lines (
            id          INTEGER PRIMARY KEY AUTOINCREMENT,
            invoice_id  INTEGER NOT NULL REFERENCES invoices (id) ON DELETE CASCADE,
            description TEXT NOT NULL,
            quantity    TEXT NOT NULL,
            unit_price  TEXT NOT NULL
        );
        CREATE TABLE settings (
            id                   INTEGER PRIMARY KEY CHECK (id = 1),
            next_invoice_number  INTEGER NOT NULL DEFAULT 1,
            solidtime_host       TEXT NOT NULL DEFAULT '',
            solidtime_port       INTEGER NOT NULL DEFAULT 5432,
            solidtime_database   TEXT NOT NULL DEFAULT '',
            solidtime_user       TEXT NOT NULL DEFAULT '',
            solidtime_password   TEXT NOT NULL DEFAULT '',
            solidtime_script     TEXT NOT NULL DEFAULT ''
        );
        INSERT INTO settings (id) VALUES (1);
        """;

    private static string[] OldSchema =>
    [
        SchemaV1,
        "ALTER TABLE business_profile ADD COLUMN hst_registration TEXT NOT NULL DEFAULT ''",
        "ALTER TABLE business_profile ADD COLUMN gst_registration TEXT NOT NULL DEFAULT ''",
        "ALTER TABLE business_profile ADD COLUMN pst_registration TEXT NOT NULL DEFAULT ''",
        "CREATE TABLE _schema_migrations (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL)",
        "INSERT INTO _schema_migrations VALUES (1, '2026-01-01T00:00:00Z'), (2, '2026-01-01T00:00:00Z')",
        "UPDATE business_profile SET name = 'Old Biz', hst_registration = 'RT0001', gst_registration = 'RT0002', pst_registration = 'RT0003'",
        "INSERT INTO customers (name, tax_kind, tax_rate1, tax_rate2) VALUES ('Acme', 'hst', '0.13', '0')",
        "INSERT INTO customers (name, tax_kind, tax_rate1, tax_rate2) VALUES ('BC Ltd', 'gstpst', '0.05', '0.07')",
        """
        INSERT INTO invoices (customer_id, invoice_date, status, number, tax_kind, tax_rate1, tax_rate2)
        VALUES (1, '2026-10-01', 'finalized', 'Invoice00001', 'hst', '0.13', '0')
        """,
    ];

    [Fact]
    public void Migration_FromOldSchema_LineDateRefDefaultToNullAndEmpty()
    {
        // A pre-011 database opens after migration and its old lines load with null date and empty ref.
        var path = SqliteDatabaseTests.TempDbPath();
        using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            connection.Open();
            foreach (var sql in OldSchema)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }
            using var seed = connection.CreateCommand();
            seed.CommandText = "INSERT INTO invoice_lines (invoice_id, description, quantity, unit_price) VALUES (1, 'Old work', '1', '10')";
            seed.ExecuteNonQuery();
        }

        var db = new SqliteDatabase(path);
        var line = new SqliteInvoiceRepository(db).GetAll().Single().Lines.Single();
        Assert.Null(line.Date);
        Assert.Equal("", line.Ref);
        Assert.Equal("Old work", line.Description);

        try { File.Delete(path); } catch { }
    }

    public void Dispose()
    {
        try { File.Delete(_db.Path); } catch { }
    }
}
