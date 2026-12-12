using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InvoicingApp.Core;
using InvoicingApp.Exports;
using InvoicingApp.Reports;
using InvoicingApp.Tests.Fakes;
using Xunit;

namespace InvoicingApp.Tests;

public class ReportsTests
{
    private static string TempPath(string extension) =>
        Path.Combine(Path.GetTempPath(), $"report-{Guid.NewGuid():N}{extension}");

    private static (FakeCustomerRepository customers, FakeInvoiceRepository invoices, FakeTaxRepository taxes, int HstId, int GstId, int PstId) Seed()
    {
        var taxes = new FakeTaxRepository();
        taxes.Add(new TaxDefinition { Name = "HST", Rate = 0.13m });
        taxes.Add(new TaxDefinition { Name = "GST", Rate = 0.05m });
        taxes.Add(new TaxDefinition { Name = "PST", Rate = 0.07m });
        var ids = taxes.GetAll().Select(t => t.Id).ToList();
        var customers = new FakeCustomerRepository();
        customers.Add(new Customer { Name = "Acme", TaxIds = [ids[0]] });
        customers.Add(new Customer { Name = "Beta", TaxIds = [ids[1], ids[2]] });
        var invoices = new FakeInvoiceRepository(customers, taxes);
        return (customers, invoices, taxes, ids[0], ids[1], ids[2]);
    }

    private static Invoice Draft(int customerId, DateOnly date, decimal qty, decimal price)
    {
        return new Invoice
        {
            CustomerId = customerId,
            InvoiceDate = date,
            Lines = [new InvoiceLine { Description = "Work", Quantity = qty, UnitPrice = price }],
        };
    }

    private static Dictionary<string, string?> NoFilters() => [];

    [Fact]
    public void CustomerFilterOptions_ReflectCustomersAddedAfterConstruction()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        var report = new InvoiceListingReport(invoices, customers, taxes);
        var before = report.Filters.Single(f => f.Key == "customer").Options.Count;

        customers.Add(new Customer { Name = "Newco" });

        Assert.Equal(before + 1, report.Filters.Single(f => f.Key == "customer").Options.Count);
    }

    [Fact]
    public void InvoiceListing_IncludesAllInvoicesOrderedByDate()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        invoices.Add(Draft(1, new DateOnly(2026, 3, 10), 2, 100));   // Acme draft, total 226.00
        invoices.Add(Draft(2, new DateOnly(2026, 2, 1), 1, 200));    // Beta draft, total 224.00
        var report = new InvoiceListingReport(invoices, customers, taxes);

        var result = report.Run(NoFilters());

        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(new DateOnly(2026, 2, 1).ToString("yyyy-MM-dd"), (string)result.Rows[0][1]);
        Assert.Equal(224.00m, (decimal)result.Rows[0][4]);   // 200 + 5% + 7%
        Assert.Equal(226.00m, (decimal)result.Rows[1][4]);   // 200 + 13%
        Assert.Equal("(draft)", (string)result.Rows[0][0]);
        Assert.Equal("Beta", (string)result.Rows[0][2]);
        Assert.Equal("Draft", (string)result.Rows[0][3]);
    }

    [Fact]
    public void InvoiceListing_FiltersCustomerYearStatus()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        invoices.Add(Draft(1, new DateOnly(2025, 12, 31), 1, 100));
        invoices.Add(Draft(2, new DateOnly(2026, 2, 1), 1, 200));
        invoices.Add(Draft(2, new DateOnly(2026, 5, 5), 1, 300));
        invoices.Finalize(3);
        var report = new InvoiceListingReport(invoices, customers, taxes);

        var result = report.Run(new Dictionary<string, string?>
        {
            ["customer"] = "Beta",
            ["year"] = "2026",
            ["status"] = "Draft",
        });

        var row = Assert.Single(result.Rows);
        Assert.Equal("Beta", (string)row[2]);
        Assert.Equal(224.00m, (decimal)row[4]);
    }

    [Fact]
    public void InvoiceListing_PdfSmoke()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        invoices.Add(Draft(1, new DateOnly(2026, 3, 10), 2, 100));
        var report = new InvoiceListingReport(invoices, customers, taxes);
        var path = TempPath(".pdf");

        report.WritePdf(report.Run(NoFilters()), path);

        Assert.True(File.ReadAllBytes(path).Length > 1000);
        Assert.StartsWith("%PDF", File.ReadAllText(path));
    }

    [Fact]
    public void InvoiceListing_EmptyResultStillExports()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        var report = new InvoiceListingReport(invoices, customers, taxes);

        var result = report.Run(new Dictionary<string, string?> { ["year"] = "1999" });

        Assert.Empty(result.Rows);
    }

    [Fact]
    public void TaxesCollected_DynamicColumnsPerTaxWithTotalsRow()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        var acme = Draft(1, new DateOnly(2026, 2, 1), 1, 100);   // Acme HST 13.00
        var beta = Draft(2, new DateOnly(2026, 3, 1), 1, 200); // Beta GST 10 + PST 14
        invoices.Add(acme);
        invoices.Add(beta);
        invoices.Finalize(acme.Id);
        invoices.Finalize(beta.Id);
        var report = new TaxesCollectedReport(invoices, customers, taxes);

        var result = report.Run(NoFilters());

        // One label/amount pair per distinct tax, in first-appearance order.
        Assert.Equal("HST", result.Columns[3].Header);
        Assert.Equal("HST amount", result.Columns[4].Header);
        Assert.Equal("GST", result.Columns[5].Header);
        Assert.Equal("PST", result.Columns[7].Header);

        Assert.Equal(3, result.Rows.Count);
        Assert.Equal("HST", (string)result.Rows[0][3]);
        Assert.Equal(13.00m, (decimal)result.Rows[0][4]);
        Assert.Equal("", (string)result.Rows[0][5]); // Beta tax absent on this invoice
        Assert.Equal(0m, (decimal)result.Rows[0][6]);
        Assert.Equal("GST", (string)result.Rows[1][5]);
        Assert.Equal(10.00m, (decimal)result.Rows[1][6]);
        Assert.Equal("PST", (string)result.Rows[1][7]);
        Assert.Equal(14.00m, (decimal)result.Rows[1][8]);

        Assert.True(result.HasTotalsRow);
        Assert.Equal("Total", (string)result.Rows[2][0]);
        Assert.Equal(13.00m, (decimal)result.Rows[2][4]);
        Assert.Equal(10.00m, (decimal)result.Rows[2][6]);
        Assert.Equal(14.00m, (decimal)result.Rows[2][8]);
    }

    [Fact]
    public void TaxesCollected_ExcludesDraftInvoices()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        var draft = Draft(1, new DateOnly(2026, 3, 1), 1, 100);
        var issued = Draft(1, new DateOnly(2026, 2, 1), 1, 200);
        invoices.Add(draft);
        invoices.Add(issued);
        invoices.Finalize(issued.Id);

        var result = new TaxesCollectedReport(invoices, customers, taxes).Run(NoFilters());

        // Only the finalized invoice appears, plus the totals row.
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("Total", (string)result.Rows[^1][0]);
    }

    [Fact]
    public void TaxesCollected_UsesFinalizedSnapshotEvenIfCustomerTaxesChange()
    {
        var (customers, invoices, taxes, hstId, _, _) = Seed();
        invoices.Add(Draft(2, new DateOnly(2026, 3, 1), 1, 200));
        invoices.Finalize(1); // snapshot: GST 5% + PST 7%
        var changed = customers.Get(2)!;
        changed.TaxIds = [hstId];
        customers.Update(changed);

        var result = new TaxesCollectedReport(invoices, customers, taxes).Run(NoFilters());

        // One finalized invoice row plus the totals row.
        Assert.Equal(2, result.Rows.Count);
        // Snapshot wins: GST 10 + PST 14, not HST 13% of 200.
        Assert.Equal("GST", (string)result.Rows[0][3]);
        Assert.Equal(10.00m, (decimal)result.Rows[0][4]);
        Assert.Equal("PST", (string)result.Rows[0][5]);
        Assert.Equal(14.00m, (decimal)result.Rows[0][6]);
    }

    [Fact]
    public void TaxesCollected_PdfSmoke()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        var invoice = Draft(1, new DateOnly(2026, 2, 1), 1, 100);
        invoices.Add(invoice);
        invoices.Finalize(invoice.Id);
        var report = new TaxesCollectedReport(invoices, customers, taxes);
        var path = TempPath(".pdf");

        report.WritePdf(report.Run(NoFilters()), path);

        Assert.True(File.ReadAllBytes(path).Length > 1000);
        Assert.StartsWith("%PDF", File.ReadAllText(path));
    }

    [Fact]
    public void BothReports_ExportAllThreeFormats()
    {
        var (customers, invoices, taxes, _, _, _) = Seed();
        var invoice = Draft(1, new DateOnly(2026, 2, 1), 1, 100);
        invoices.Add(invoice);
        invoices.Finalize(invoice.Id);
        IReport[] reports =
        [
            new InvoiceListingReport(invoices, customers, taxes),
            new TaxesCollectedReport(invoices, customers, taxes),
        ];

        foreach (var report in reports)
        {
            var result = report.Run(NoFilters());
            var pdf = TempPath(".pdf");
            var xlsx = TempPath(".xlsx");
            var csv = TempPath(".csv");

            report.WritePdf(result, pdf);
            ReportFileWriters.WriteExcel(result, xlsx);
            ReportFileWriters.WriteCsv(result, csv);

            Assert.True(File.ReadAllBytes(pdf).Length > 1000, $"{report.Title} pdf");
            Assert.True(File.Exists(xlsx), $"{report.Title} xlsx");
            var csvLines = File.ReadAllLines(csv);
            Assert.Equal(report.Title, csvLines[0]);
            Assert.Equal("Number,Date,Customer", string.Join(",", csvLines[1].Split(',')[..3]));
            Assert.True(csvLines.Length >= 3, $"{report.Title} csv rows");
        }
    }

    [Fact]
    public void WriteCsv_PrefixesFormulaLikeTextAndKeepsMoneyPlain()
    {
        var result = new ReportResult("R",
            [new ReportColumn("Text", false), new ReportColumn("Money", true)],
            [[ "=1+1", -5m ]],
            HasTotalsRow: false);
        var path = TempPath(".csv");

        ReportFileWriters.WriteCsv(result, path);

        var row = File.ReadAllLines(path)[2];
        Assert.Contains("'=1+1", row);   // neutralized for Excel's CSV formula import
        Assert.Contains(",-5.00", row);  // money stays a plain number
    }
}
