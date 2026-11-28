using System.IO;
using InvoicingApp.Core;
using InvoicingApp.Reports;
using Xunit;

namespace InvoicingApp.Tests;

public class InvoiceThemeTests
{
    public static TheoryData<string> AllThemes => new(AppSettings.InvoiceThemes);

    [Theory]
    [MemberData(nameof(AllThemes))]
    public void Generate_ProducesPdf_ForEveryTheme(string theme)
    {
        var path = Path.Combine(Path.GetTempPath(), $"theme-{theme.Replace(' ', '-')}.pdf");
        InvoiceReport.Generate(Sample(), path, theme);
        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Theory]
    [MemberData(nameof(AllThemes))]
    public void RenderThemePng_ProducesPngImage(string theme)
    {
        var png = InvoiceReport.RenderThemePng(theme);
        Assert.True(png.Length > 1000);
        // PNG magic number.
        Assert.Equal(0x89, png[0]);
        Assert.Equal((byte)'P', png[1]);
    }

    private static InvoiceDocumentData Sample()
    {
        var invoice = new Invoice
        {
            Number = "Invoice00001",
            InvoiceDate = new DateOnly(2026, 11, 27),
            Lines =
            {
                new InvoiceLine { Description = "Work", Quantity = 2m, UnitPrice = 50m },
                new InvoiceLine { Kind = LineKind.Note, Description = "Materials not included." },
                new InvoiceLine { Kind = LineKind.Subtotal, Description = "Subtotal" },
            },
        };
        var totals = InvoiceTotalsCalculator.Calculate(invoice.Lines,
            [new InvoiceTax { Name = "HST", Rate = 0.13m, Registration = "RT1", Amount = 0m }]);
        return new InvoiceDocumentData(
            new BusinessProfile { Name = "Test", Address = "", Email = "", Phone = "" },
            new Customer { Name = "Client", Address = "", Email = "" },
            invoice, totals);
    }
}
