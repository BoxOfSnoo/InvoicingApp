using System;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using InvoicingApp.Core;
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
}
