using System;
using System.Globalization;
using System.IO;
using ClosedXML.Excel;
using InvoicingApp.Core;
using InvoicingApp.Exports;
using Xunit;

namespace InvoicingApp.Tests;

public class InvoiceExcelReportTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("xlsx-").FullName;

    private static InvoiceDocumentData Sample(decimal qty, decimal price)
    {
        var profile = new BusinessProfile { Name = "My Dev Shop", Address = "123 St", Email = "me@x.test", Phone = "555", PaymentTermsList = ["Net 30"] };
        var customer = new Customer { Name = "Acme", Address = "456 Ave", Email = "ap@acme.test", HourlyRate = 85m, PaymentTerms = "" };
        var invoice = new Invoice
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateOnly(2026, 11, 27),
            Number = "Invoice00042",
            Status = InvoiceStatus.Finalized,
            Taxes =
            [
                new InvoiceTax { Name = "GST", Rate = 0.05m, Registration = "" },
                new InvoiceTax { Name = "PST", Rate = 0.07m, Registration = "PST-001" },
            ],
            Notes = "Thanks!",
            Lines = [new InvoiceLine { Description = "Feature work", Quantity = qty, UnitPrice = price }],
        };
        return new InvoiceDocumentData(profile, customer, invoice, InvoiceTotalsCalculator.Calculate(invoice.Lines, invoice.Taxes));
    }

    [Fact]
    public void Generate_WritesHeaderLinesAndTotalsMatchingCalculator()
    {
        var data = Sample(2m, 33.333m);
        var path = Path.Combine(_dir, "Invoice00042.xlsx");

        InvoiceExcelReport.Generate(data, path);

        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheets.First();

        Assert.Equal("My Dev Shop", sheet.Cell(1, 1).GetString());
        Assert.Equal("Invoice", sheet.Cell(5, 1).GetString());
        Assert.Equal("Invoice00042", sheet.Cell(5, 2).GetString());
        Assert.Equal("Acme", sheet.Cell(8, 2).GetString());

        // Header row for lines at fixed position given the sample header block.
        Assert.Equal("Description", sheet.Cell(12, 1).GetString());
        Assert.Equal("Feature work", sheet.Cell(13, 1).GetString());
        Assert.Equal(2m, sheet.Cell(13, 2).GetValue<decimal>());
        Assert.Equal(66.666m, sheet.Cell(13, 4).GetValue<decimal>(), 3);

        Assert.Equal("Subtotal", sheet.Cell(15, 3).GetString());
        Assert.Equal(data.Totals.Subtotal, sheet.Cell(15, 4).GetValue<decimal>());
        Assert.Equal("GST", sheet.Cell(16, 3).GetString());
        Assert.Equal(data.Totals.Taxes[0].Amount, sheet.Cell(16, 4).GetValue<decimal>());
        Assert.Equal("PST (No. PST-001)", sheet.Cell(17, 3).GetString());
        Assert.Equal(data.Totals.Taxes[1].Amount, sheet.Cell(17, 4).GetValue<decimal>());
        Assert.Equal("Total", sheet.Cell(18, 3).GetString());
        Assert.Equal(data.Totals.GrandTotal, sheet.Cell(18, 4).GetValue<decimal>());
        Assert.Equal("Notes", sheet.Cell(20, 1).GetString());
        Assert.Equal("Payment terms", sheet.Cell(21, 1).GetString());
        Assert.Equal("Net 30", sheet.Cell(21, 2).GetString()); // profile terms: customer's are blank
    }

    [Fact]
    public void TaxLabel_ShowsRegistrationWhenPresent()
    {
        Assert.Equal("HST", InvoiceDocumentData.TaxLabel(new InvoiceTax { Name = "HST", Rate = 0.13m, Registration = "" }));
        Assert.Equal("HST (No. RT0001)", InvoiceDocumentData.TaxLabel(new InvoiceTax { Name = "HST", Rate = 0.13m, Registration = "RT0001" }));
    }

    [Fact]
    public void PaymentTermsText_CustomerWinsOverProfile()
    {
        var data = Sample(2m, 33.333m);
        Assert.Equal("Net 30", data.PaymentTermsText); // customer blank → profile terms

        data.Customer.PaymentTerms = "Net 45";
        Assert.Equal("Net 45", data.PaymentTermsText);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }
}
