using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using ClosedXML.Excel;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Data;
using InvoicingApp.Exports;
using InvoicingApp.Reports;
using InvoicingApp.Tests.Fakes;
using Xunit;

namespace InvoicingApp.Tests;

/// <summary>End-to-end pipeline against a real SQLite file: profile → taxes → customers →
/// drafts → spreadsheet import → solidtime pick → finalize → PDF/Excel export → mark paid.
/// (UI clicks themselves are covered by the same VM logic tested elsewhere.)</summary>
public class EndToEndTests
{
    [Fact]
    public void Full_InvoiceLifecycle_WorksAndExports()
    {
        var dir = Directory.CreateTempSubdirectory("e2e-").FullName;
        var dbPath = Path.Combine(dir, "invoices.db");
        var db = new SqliteDatabase(dbPath);
        var profile = new SqliteBusinessProfileRepository(db);
        var taxesRepo = new SqliteTaxRepository(db);
        var customers = new SqliteCustomerRepository(db);
        var invoices = new SqliteInvoiceRepository(db);

        // 1. Business profile.
        profile.Save(new BusinessProfile { Name = "My Dev Shop", Address = "123 St", Email = "me@x.test", PaymentTermsList = ["Net 30"] });

        // 2. Taxes: HST and a GST+PST pair.
        var hst = new TaxDefinition { Name = "HST", Rate = 0.13m, Registration = "RT0001" };
        var gst = new TaxDefinition { Name = "GST", Rate = 0.05m, Registration = "RT0002" };
        var pst = new TaxDefinition { Name = "PST", Rate = 0.07m, Registration = "RT0003" };
        taxesRepo.Add(hst);
        taxesRepo.Add(gst);
        taxesRepo.Add(pst);

        // 3. Customers select their taxes.
        var hstCustomer = new Customer { Name = "Acme", Email = "ap@acme.test", HourlyRate = 85m, TaxIds = [hst.Id] };
        var gstPstCustomer = new Customer { Name = "BC Ltd", Email = "ap@bc.test", HourlyRate = 90m, TaxIds = [gst.Id, pst.Id] };
        customers.Add(hstCustomer);
        customers.Add(gstPstCustomer);

        // 4. Draft invoice for the HST customer.
        var invoice = new Invoice { CustomerId = hstCustomer.Id, InvoiceDate = new DateOnly(2026, 11, 27) };
        invoices.Add(invoice);

        // 5. Spreadsheet import: write a sample sheet, read, map, validate, append.
        var sheetPath = Path.Combine(dir, "jobs.xlsx");
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet();
            sheet.Cell(1, 1).Value = "Task"; sheet.Cell(1, 2).Value = "Hours"; sheet.Cell(1, 3).Value = "Rate";
            sheet.Cell(2, 1).Value = "Setup env"; sheet.Cell(2, 2).Value = "1.5"; sheet.Cell(2, 3).Value = "85";
            sheet.Cell(3, 1).Value = "Feature A"; sheet.Cell(3, 2).Value = "2"; sheet.Cell(3, 3).Value = "85";
            workbook.SaveAs(sheetPath);
        }

        var preview = SpreadsheetReader.Read(sheetPath);
        var (lines, errors) = InvoiceImporter.Import(preview, ColumnMapping.Suggest(preview.Headers));
        Assert.Empty(errors);
        foreach (var line in lines) invoice.Lines.Add(line);

        // 6. Solidtime pick (fake connector) appended as a summary line with child lines.
        var connector = new FakeSolidtimeConnector
        {
            ScriptResult = [new SolidtimeEntry("Website", "Nov 03", 3m, "Deploy", "03:00", null)],
        };
        var entries = connector.RunScript(new SolidtimeSettings("h", 5432, "d", "u", "p", "SELECT 1"));
        foreach (var line in SolidtimeProjection.ToLines(entries, hstCustomer.HourlyRate))
            invoice.Lines.Add(line);

        invoices.Update(invoice);
        Assert.Equal(4, invoices.Get(invoice.Id).Lines.Count);

        // 7. Finalize: snapshot + sequential number.
        var number = invoices.Finalize(invoice.Id);
        Assert.Equal("Invoice00001", number);
        var stored = invoices.Get(invoice.Id);
        Assert.Equal(InvoiceStatus.Finalized, stored.Status);
        var snapshot = Assert.Single(stored.Taxes);
        Assert.Equal("HST", snapshot.Name);
        Assert.Equal(0.13m, snapshot.Rate);
        Assert.Equal("RT0001", snapshot.Registration);

        // 8. Exports use the shared calculator.
        var data = new InvoiceDocumentData(
            profile.Get(), hstCustomer, stored,
            InvoiceTotalsCalculator.Calculate(stored, hstCustomer, taxesRepo.GetAll()));
        Assert.Equal(6.5m * 85m, data.Totals.Subtotal); // 1.5h + 2h + 3h all at 85
        Assert.Equal(71.83m, data.Totals.Taxes.Single().Amount); // 13% of 552.50, half-up 2dp

        var pdfPath = Path.Combine(dir, "Invoice00001.pdf");
        InvoiceReport.Generate(data, pdfPath);
        Assert.True(new FileInfo(pdfPath).Length > 1000);

        var xlsxPath = Path.Combine(dir, "Invoice00001.xlsx");
        InvoiceExcelReport.Generate(data, xlsxPath);
        using (var workbook = new XLWorkbook(xlsxPath))
            Assert.Equal(3, workbook.Worksheets.First().RowsUsed().Count(r => r.Cell(1).GetString() == "Setup env" || r.Cell(1).GetString() == "Feature A" || r.Cell(1).GetString() == "Nov-03 – Deploy"));

        // 9. Mark paid.
        invoices.MarkPaid(invoice.Id, DateOnly.FromDateTime(DateTime.Today));
        Assert.Equal(InvoiceStatus.Paid, invoices.Get(invoice.Id).Status);

        // 10. Second customer finalizes to the next sequential number with two taxes.
        var second = new Invoice { CustomerId = gstPstCustomer.Id, InvoiceDate = new DateOnly(2026, 11, 27) };
        second.Lines.Add(new InvoiceLine { Description = "Dev work", Quantity = 1m, UnitPrice = 200m });
        invoices.Add(second);
        Assert.Equal("Invoice00002", invoices.Finalize(second.Id));
        var secondStored = invoices.Get(second.Id);
        Assert.Equal(["GST", "PST"], secondStored.Taxes.Select(t => t.Name));

        // Taxes never compound: both apply to the 200.00 subtotal (10 + 14), not to each other.
        var secondTotals = InvoiceTotalsCalculator.Calculate(secondStored, gstPstCustomer, taxesRepo.GetAll());
        Assert.Equal(10.00m, secondTotals.Taxes[0].Amount);
        Assert.Equal(14.00m, secondTotals.Taxes[1].Amount);
        Assert.Equal(224.00m, secondTotals.GrandTotal);
    }

    [Fact]
    public void Backup_VacuumIntoIsRestorable()
    {
        var dir = Directory.CreateTempSubdirectory("backup-").FullName;
        var dbPath = Path.Combine(dir, "invoices.db");
        var db = new SqliteDatabase(dbPath);
        var customers = new SqliteCustomerRepository(db);
        var customer = new Customer { Name = "Acme", HourlyRate = 85m };
        customers.Add(customer);

        var backupPath = Path.Combine(dir, "backup.db");
        SqliteDatabase.BackupTo(dbPath, backupPath);

        // A fresh database on the backup file sees the same data (migrations idempotent).
        var restored = new SqliteCustomerRepository(new SqliteDatabase(backupPath));
        Assert.Equal("Acme", restored.GetAll().Single().Name);
    }

    [Fact]
    public void Backup_TargetEqualToLiveDatabase_ThrowsAndKeepsData()
    {
        var dir = Directory.CreateTempSubdirectory("backup-").FullName;
        var dbPath = Path.Combine(dir, "invoices.db");
        var db = new SqliteDatabase(dbPath);
        new SqliteCustomerRepository(db).Add(new Customer { Name = "Acme", HourlyRate = 85m });

        Assert.Throws<InvalidOperationException>(() => SqliteDatabase.BackupTo(dbPath, dbPath));

        // The live database survived the refused backup.
        Assert.Equal("Acme", new SqliteCustomerRepository(new SqliteDatabase(dbPath)).GetAll().Single().Name);
    }

    // --- solidtime tagging over the mock API ---

    /// <summary>Stateful solidtime mock: tag list, two entries (e1 unbilled, e2 already
    /// invoiced-tagged), and writes that mutate entry tags so the next pull sees the result.
    /// FailWrites simulates a failing solidtime for the retry test.</summary>
    private sealed class MockSolidtime
    {
        public Dictionary<string, List<string>> EntryTags { get; } = new()
        {
            ["e1"] = [],
            ["e2"] = ["tag-invoiced"],
        };
        public Dictionary<string, string> TagIds { get; } = new() { ["invoiced"] = "tag-invoiced" };
        public bool FailWrites;

        public FakeHttpHandler Handler { get; }

        public MockSolidtime() => Handler = new FakeHttpHandler(Respond);

        private HttpResponseMessage Respond(HttpRequestMessage request)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/tags"))
            {
                if (request.Method == HttpMethod.Post)
                {
                    var name = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(request)).RootElement
                        .GetProperty("name").GetString()!;
                    TagIds[name] = "tag-" + name;
                    return FakeHttpHandler.Json(System.Net.HttpStatusCode.Created,
                        """{"data":{"id":"tag-NAME","name":"NAME"}}""".Replace("NAME", name));
                }
                var tagJson = string.Join(",", TagIds.Select(t => $"{{\"id\":\"{t.Value}\",\"name\":\"{t.Key}\"}}"));
                return FakeHttpHandler.Json(System.Net.HttpStatusCode.OK, $$"""{"data":[{{tagJson}}]}""");
            }
            if (path.EndsWith("/projects"))
                return FakeHttpHandler.Json(System.Net.HttpStatusCode.OK,
                    """{"data":[{"id":"p1","name":"Website","billable_rate":8500}]}""");
            if (request.Method == HttpMethod.Patch || request.Method == HttpMethod.Put)
            {
                if (FailWrites)
                    return FakeHttpHandler.Json(System.Net.HttpStatusCode.InternalServerError, "{}");
                var body = System.Text.Json.JsonDocument.Parse(FakeHttpHandler.Body(request)).RootElement;
                var tags = body.TryGetProperty("tags", out var direct)
                    ? ReadTags(direct)
                    : ReadTags(body.GetProperty("changes").GetProperty("tags"));
                if (request.Method == HttpMethod.Patch)
                    foreach (var id in body.GetProperty("ids").EnumerateArray())
                        EntryTags[id.GetString()!] = tags.ToList();
                else
                    EntryTags[path.Split('/').Last()] = tags;
                return FakeHttpHandler.Json(System.Net.HttpStatusCode.OK,
                    """{"success":["e1"],"error":[]}""");
            }
            return FakeHttpHandler.Json(System.Net.HttpStatusCode.OK,
                $$"""
                {"data":[
                    {"id":"e1","start":"2026-11-03T14:00:00Z","end":"2026-11-03T16:00:00Z","duration":7200,"description":"Deploy","project_id":"p1","tags":[{{TagList("e1")}}],"billable":true},
                    {"id":"e2","start":"2026-10-03T14:00:00Z","end":"2026-10-03T15:00:00Z","duration":3600,"description":"Fix","project_id":"p1","tags":[{{TagList("e2")}}],"billable":true}
                ]}
                """);
        }

        private static List<string> ReadTags(System.Text.Json.JsonElement array) =>
            array.EnumerateArray().Select(t => t.GetString()!).ToList();

        private string TagList(string id) =>
            string.Join(",", (EntryTags.TryGetValue(id, out var tags) ? tags : []).Select(t => $"\"{t}\""));
    }

    private static (InvoiceListViewModel Vm, MockSolidtime Mock, SolidtimeSettings PullSettings) CreateTaggingVm(
        SqliteDatabase db, ICustomerRepository customers, IBusinessProfileRepository profile, ITaxRepository taxes)
    {
        var mock = new MockSolidtime();
        var settings = new FakeSettingsRepository
        {
            Stored = new AppSettings
            {
                SolidtimeConnectionType = "api",
                SolidtimeApiEndpoint = "https://solidtime.example",
                SolidtimeApiToken = "token-1",
                SolidtimeApiOrganizationId = "org-9",
            },
        };
        var vm = new InvoiceListViewModel(
            new SqliteInvoiceRepository(db), customers, profile, taxes,
            new SolidtimeApiConnector(mock.Handler), settings);
        return (vm, mock, SolidtimeDefaults.FromAppSettings(settings.Get()));
    }

    [Fact]
    public async Task Finalize_OverMockApi_TagsEntriesAndNextPullSkipsThem()
    {
        var dir = Directory.CreateTempSubdirectory("e2e-tag-").FullName;
        var db = new SqliteDatabase(Path.Combine(dir, "invoices.db"));
        var profile = new SqliteBusinessProfileRepository(db);
        var customers = new SqliteCustomerRepository(db);
        profile.Save(new BusinessProfile { Name = "My Dev Shop" });
        var customer = new Customer { Name = "Acme", HourlyRate = 85m };
        customers.Add(customer);
        var (vm, mock, pullSettings) = CreateTaggingVm(db, customers, profile, new SqliteTaxRepository(db));

        // Import: the pull skips e2 (already invoiced-tagged) and carries e1's id into the line.
        vm.SelectedCustomer = customer;
        vm.AddImportedLines(SolidtimeProjection.ToLines(
            new SolidtimeApiConnector(mock.Handler).RunScript(pullSettings), customer.HourlyRate));
        vm.SaveCommand.Execute(null);
        var invoiceId = vm.SelectedInvoice!.Id;

        await vm.FinalizeInvoiceCommand.ExecuteAsync(null);

        var stored = new SqliteInvoiceRepository(db).Get(invoiceId)!;
        Assert.Equal(InvoiceStatus.Finalized, stored.Status);
        Assert.Equal("Invoice00001", stored.Number);
        var year = DateTime.Today.Year.ToString();
        Assert.Equal(
            new[] { "tag-invoiced", "tag-Invoice00001", "tag-" + year }.OrderBy(t => t),
            mock.EntryTags["e1"].OrderBy(t => t));
        Assert.Contains("Tagged 1 solidtime entry", vm.StatusMessage);

        // The next pull sees e1 as invoiced: nothing left to import.
        Assert.Empty(new SolidtimeApiConnector(mock.Handler).RunScript(pullSettings));
    }

    [Fact]
    public async Task TagRetry_AfterFailedFinalize_TagsEntriesAndSecondRunChangesNothing()
    {
        var dir = Directory.CreateTempSubdirectory("e2e-retry-").FullName;
        var db = new SqliteDatabase(Path.Combine(dir, "invoices.db"));
        var profile = new SqliteBusinessProfileRepository(db);
        var customers = new SqliteCustomerRepository(db);
        profile.Save(new BusinessProfile { Name = "My Dev Shop" });
        var customer = new Customer { Name = "Acme", HourlyRate = 85m };
        customers.Add(customer);
        var (vm, mock, pullSettings) = CreateTaggingVm(db, customers, profile, new SqliteTaxRepository(db));
        mock.FailWrites = true;

        vm.SelectedCustomer = customer;
        vm.AddImportedLines(SolidtimeProjection.ToLines(
            new SolidtimeApiConnector(mock.Handler).RunScript(pullSettings), customer.HourlyRate));
        vm.SaveCommand.Execute(null);
        var invoiceId = vm.SelectedInvoice!.Id;

        await vm.FinalizeInvoiceCommand.ExecuteAsync(null);

        // The finalize stands despite the tagging failure.
        Assert.Equal(InvoiceStatus.Finalized, new SqliteInvoiceRepository(db).Get(invoiceId)!.Status);
        Assert.Contains("Tagging solidtime failed", vm.StatusMessage);
        Assert.Empty(mock.EntryTags["e1"]);

        mock.FailWrites = false;
        await vm.TagEntriesCommand.ExecuteAsync(null);

        Assert.Contains("Tagged 1 solidtime entry", vm.StatusMessage);
        var afterRetry = mock.EntryTags["e1"].OrderBy(t => t).ToList();
        Assert.NotEmpty(afterRetry);

        // Tagging merges, so a second run changes nothing.
        await vm.TagEntriesCommand.ExecuteAsync(null);
        Assert.Equal(afterRetry, mock.EntryTags["e1"].OrderBy(t => t).ToList());
    }
}
