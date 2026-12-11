using System;
using System.IO;
using System.Linq;
using InvoicingApp.Core;
using InvoicingApp.Reports;
using Xunit;

namespace InvoicingApp.Tests;

public class InvoiceReportTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("pdf-").FullName;

    [Fact]
    public void Generate_WritesNonEmptyPdfFromSharedCalculatorTotals()
    {
        var profile = new BusinessProfile { Name = "My Dev Shop", Address = "123 St", Email = "me@x.test", PaymentTermsList = ["Net 30"] };
        var customer = new Customer { Name = "Acme", Address = "456 Ave", Email = "ap@acme.test", HourlyRate = 85m };
        var invoice = new Invoice
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateOnly(2026, 11, 27),
            Number = "Invoice00042",
            Status = InvoiceStatus.Finalized,
            Taxes = [new InvoiceTax { Name = "HST", Rate = 0.13m, Registration = "RT0001" }],
            Notes = "Thanks!",
            Lines =
            [
                new InvoiceLine { Description = "Feature A", Quantity = 2m, UnitPrice = 33.333m },
                new InvoiceLine { Description = "Feature B", Quantity = 1m, UnitPrice = 100m },
            ],
        };
        var data = new InvoiceDocumentData(profile, customer, invoice, InvoiceTotalsCalculator.Calculate(invoice.Lines, invoice.Taxes));
        var path = Path.Combine(_dir, "Invoice00042.pdf");

        InvoiceReport.Generate(data, path);

        Assert.True(File.Exists(path));
        Assert.True(new FileInfo(path).Length > 1000, "PDF should be a real document, not a stub.");
        // PDF magic header.
        Assert.Equal(0x25, File.ReadAllBytes(path).First());
    }

    [Fact]
    public void Generate_LineWithDateAndRef_ProducesDocument()
    {
        var profile = new BusinessProfile { Name = "My Dev Shop", Address = "123 St", Email = "me@x.test", PaymentTermsList = ["Net 30"] };
        var customer = new Customer { Name = "Acme", Address = "456 Ave", Email = "ap@acme.test", HourlyRate = 85m };
        var invoice = new Invoice
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateOnly(2026, 11, 27),
            Number = "Invoice00043",
            Status = InvoiceStatus.Finalized,
            Lines =
            [
                // Same line the editor composes: date + ref + description render as display text.
                new InvoiceLine { Date = new DateOnly(2026, 10, 30), Ref = "4084", Description = "Swiss Connection", Quantity = 1m, UnitPrice = 166.06m },
            ],
        };
        var data = new InvoiceDocumentData(profile, customer, invoice, InvoiceTotalsCalculator.Calculate(invoice.Lines, []));
        var path = Path.Combine(_dir, "Invoice00043.pdf");

        InvoiceReport.Generate(data, path);

        Assert.True(File.Exists(path));
        Assert.True(new FileInfo(path).Length > 1000);
    }

    [Fact]
    public void ElegantBoutiqueFooter_IncludesNotesAndThankYou_NotRegistrations()
    {
        var invoice = new Invoice
        {
            InvoiceDate = new DateOnly(2026, 11, 27),
            Taxes = [new InvoiceTax { Name = "HST", Rate = 0.13m, Registration = "RT0001" }],
            Notes = "Thanks!",
            Lines = [new InvoiceLine { Description = "Work", Quantity = 1m, UnitPrice = 50m }],
        };
        var data = new InvoiceDocumentData(
            new BusinessProfile { Name = "Test", Address = "" },
            new Customer { Name = "Client" },
            invoice,
            InvoiceTotalsCalculator.Calculate(invoice.Lines, invoice.Taxes));

        var lines = InvoiceReport.ElegantBoutiqueFooterLines(data);

        Assert.Contains("Thanks!", lines);
        Assert.Contains("Thank you for your business.", lines);
        // Registrations live in the page footer now.
        Assert.DoesNotContain(lines, line => line.Contains("RT0001"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }
}
