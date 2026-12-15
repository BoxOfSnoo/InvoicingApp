using System;
using System.Globalization;
using System.Linq;
using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

/// <summary>Renders a single invoice to PDF in one of the selectable themes (see AppSettings.InvoiceThemes).</summary>
public static partial class InvoiceReport
{
    public static void Generate(InvoiceDocumentData data, string path) => Generate(data, path, AppSettings.InvoiceThemes[0]);

    public static void Generate(InvoiceDocumentData data, string path, string theme)
    {
        Build(data, theme).GeneratePdf(path);
    }

    /// <summary>Renders one page of sample data in the given theme, for the Settings preview.</summary>
    public static byte[] RenderThemePng(string theme) =>
        Build(SampleData(), theme).GenerateImages().First();

    private static Document Build(InvoiceDocumentData data, string theme) => Document.Create(container =>
    {
        container.Page(page =>
        {
            switch (theme)
            {
                case "Modern Accent":
                    ComposeModernAccent(page, data);
                    break;
                case "Elegant Boutique":
                    ComposeElegantBoutique(page, data);
                    break;
                case "Bold Statement":
                    ComposeBoldStatement(page, data);
                    break;
                case "Compact Pro":
                    ComposeCompactPro(page, data);
                    break;
                default:
                    ComposeClassicMinimal(page, data);
                    break;
            }

            // Registrations sit in the page footer of every theme, so they repeat on each page.
            if (data.RegistrationLines.Count > 0)
                page.Footer().Column(footer =>
                {
                    foreach (var registration in data.RegistrationLines)
                        footer.Item().Text(registration).FontSize(8);
                });
        });
    });

    private static string Money(decimal value) => CurrencyText.Format(value);
    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>Display form of the stored number: bare digits get the "Invoice " prefix here
    /// (the prefix is never stored); legacy rows that already carry it render unchanged.</summary>
    private static string DisplayNumber(string? number, string draftFallback) =>
        number is { Length: > 0 } n
            ? n.StartsWith("Invoice", StringComparison.Ordinal) ? n : $"Invoice {n}"
            : draftFallback;

    private static void FooterNotes(IContainer container, InvoiceDocumentData data)
    {
        if (data.Invoice.Notes == "")
            return;
        container.Column(footer =>
        {
            footer.Spacing(2);
            footer.Item().Text($"Notes: {data.Invoice.Notes}");
        });
    }

    /// <summary>Colored header band (name/address left, invoice number right) shared by Modern Accent and Bold Statement;
    /// themes differ only in the style parameters. The number renders through <see cref="DisplayNumber"/>.</summary>
    private static void ColoredHeaderBand(ColumnDescriptor column, InvoiceDocumentData data,
        Color background, float bandPadding, float nameFontSize, Color addressFontColor,
        string numberDraftFallback, float numberFontSize, bool numberIsBold, Color numberFontColor)
    {
        column.Item().Background(background).Padding(bandPadding).Row(band =>
        {
            band.RelativeItem().Column(c =>
            {
                c.Item().Text(data.Profile.Name).FontSize(nameFontSize).Bold().FontColor(Colors.White);
                c.Item().Text(data.Profile.Address).FontSize(10).FontColor(addressFontColor);
            });
            var number = band.RelativeItem().AlignRight().Text(DisplayNumber(data.Invoice.Number, numberDraftFallback))
                .FontSize(numberFontSize);
            if (numberIsBold)
                number.Bold();
            number.FontColor(numberFontColor);
        });
    }

    /// <summary>Billed-to block (label, customer name, address, optional email) shared by the item-layout themes —
    /// Classic Minimal, Modern Accent, Elegant Boutique, Bold Statement. Compact Pro keeps its own single-line layout.</summary>
    private static void BilledToItems(ColumnDescriptor column, InvoiceDocumentData data,
        bool includeEmail = true, bool mergeAddressAndEmail = false, float labelPaddingTop = 0)
    {
        column.Item().PaddingTop(labelPaddingTop).Text("BILLED TO").FontSize(8).FontColor(Colors.Grey.Darken2);
        column.Item().Text(data.Customer.Name).SemiBold();
        if (mergeAddressAndEmail)
        {
            column.Item().Text($"{data.Customer.Address}  {data.Customer.Email}").FontColor(Colors.Grey.Darken1);
            return;
        }
        column.Item().Text(data.Customer.Address).FontColor(Colors.Grey.Darken1);
        if (includeEmail)
            column.Item().Text(data.Customer.Email).FontColor(Colors.Grey.Darken1);
    }

    /// <summary>Style parameters for the grand-total row emitted by <see cref="TotalsSummaryRows"/>;
    /// a non-null <see cref="SeparatorColor"/> draws the hairline pair above the total (two-row layout).</summary>
    private sealed record GrandTotalStyle(
        float PaddingTop,
        float FontSize,
        bool Bold,
        Color? SeparatorColor = null,
        Color? Background = null,
        float PaddingVertical = 0,
        float PaddingHorizontal = 0,
        Color? LabelColor = null,
        Color? ValueColor = null);

    /// <summary>Subtotal and per-tax rows of the totals block, aligned to the line table's last two columns,
    /// followed by the grand-total row styled by <paramref name="grandTotal"/>.
    /// cellPadding matches the line rows' horizontal padding so the right edges line up.
    /// rowPaddingVertical adds breathing room to the summary rows; overlineColor draws a hairline above the Subtotal.</summary>
    private static void TotalsSummaryRows(TableDescriptor table, InvoiceDocumentData data, GrandTotalStyle grandTotal, Color? labelColor = null, float cellPadding = 0, float rowPaddingVertical = 0, Color? overlineColor = null)
    {
        void Row(string label, decimal amount)
        {
            table.Cell();
            table.Cell();
            var span = table.Cell().PaddingVertical(rowPaddingVertical).PaddingHorizontal(cellPadding).AlignRight().Text(label);
            if (labelColor is { } color)
                span.FontColor(color);
            table.Cell().PaddingVertical(rowPaddingVertical).PaddingHorizontal(cellPadding).AlignRight().Text(Money(amount));
        }

        if (overlineColor is { } overline)
        {
            table.Cell().ColumnSpan(2).BorderTop(0.5f).BorderColor(overline);
            table.Cell().BorderTop(0.5f).BorderColor(overline);
            table.Cell().BorderTop(0.5f).BorderColor(overline);
        }

        Row("Subtotal", data.Totals.Subtotal);
        foreach (var tax in data.Totals.Taxes)
            Row(tax.Label, tax.Amount);

        table.Cell(); table.Cell();
        if (grandTotal.SeparatorColor is { } separator)
        {
            table.Cell().PaddingTop(grandTotal.PaddingTop).LineHorizontal(0.5f).LineColor(separator);
            table.Cell().PaddingTop(grandTotal.PaddingTop).LineHorizontal(0.5f).LineColor(separator);
            table.Cell(); table.Cell();
        }

        IContainer TotalCell()
        {
            var c = table.Cell().PaddingTop(grandTotal.PaddingTop);
            if (grandTotal.Background is { } background)
                c = c.Background(background);
            if (grandTotal.PaddingVertical > 0)
                c = c.PaddingVertical(grandTotal.PaddingVertical);
            if (grandTotal.PaddingHorizontal > 0)
                c = c.PaddingHorizontal(grandTotal.PaddingHorizontal);
            return c.AlignRight();
        }

        void TotalRow(string text, Color? fontColor)
        {
            var descriptor = TotalCell().Text(text);
            if (grandTotal.Bold)
                descriptor.Bold();
            descriptor.FontSize(grandTotal.FontSize);
            if (fontColor is { } color)
                descriptor.FontColor(color);
        }

        TotalRow("Total", grandTotal.LabelColor);
        TotalRow(Money(data.Totals.GrandTotal), grandTotal.ValueColor);
    }

    /// <summary>Writes the row for one computed line — note, subtotal, indented child or main priced line —
    /// dispatching on the line kind, so adding a kind means editing here only. Theme styling arrives through
    /// the parameters; <paramref name="mainStyle"/> decorates each cell of a main line.</summary>
    private static void AppendLineRow(TableDescriptor table, ComputedLine computed, Func<IContainer, IContainer> mainStyle,
        int index = -1, Color? stripe = null, bool bordered = false, float cellPadding = 0)
    {
        var line = computed.Line;
        // Striped themes paint every row (white on even indices); unstriped themes paint none.
        Color? background = null;
        if (stripe is { } stripeColor)
            background = index % 2 == 0 ? Colors.White : stripeColor;
        IContainer Cell()
        {
            var c = bordered ? table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2) : table.Cell();
            return (background is { } bg ? c.Background(bg) : c).PaddingHorizontal(cellPadding);
        }

        if (line.Kind == LineKind.Note)
        {
            Cell().PaddingVertical(1).PaddingLeft(computed.Level * 10).Text(line.DisplayText)
                .Italic().FontColor(Colors.Grey.Darken1);
            Cell();
            Cell();
            Cell();
            return;
        }

        if (line.Kind == LineKind.Subtotal)
        {
            Cell();
            Cell();
            Cell().BorderTop(0.75f).BorderColor(Colors.Grey.Lighten1).PaddingTop(3).AlignRight()
                .Text(line.Description == "" ? "Subtotal" : line.Description).SemiBold();
            Cell().BorderTop(0.75f).BorderColor(Colors.Grey.Lighten1).PaddingTop(3).AlignRight()
                .Text(Money(computed.Total)).Bold();
            return;
        }

        if (computed.Level > 0)
        {
            mainStyle(Cell().PaddingVertical(1)).PaddingLeft(12 + computed.Level * 10).Text(line.DisplayText)
                .FontSize(8).FontColor(Colors.Grey.Darken1);
            mainStyle(Cell().PaddingVertical(1)).AlignRight().Text(Number(computed.Quantity)).FontSize(8).FontColor(Colors.Grey.Darken1);
            mainStyle(Cell());
            mainStyle(Cell());
            return;
        }

        var description = mainStyle(Cell()).Text(line.DisplayText);
        if (computed.IsSummary)
            description.SemiBold();
        mainStyle(Cell()).AlignRight().Text(Number(computed.Quantity));
        mainStyle(Cell()).AlignRight().Text(Money(computed.UnitPrice));
        mainStyle(Cell()).AlignRight().Text(Money(computed.Total));
    }

    private static void LineTableColumns(TableDescriptor table)
    {
        table.ColumnsDefinition(columns =>
        {
            columns.RelativeColumn();
            columns.ConstantColumn(55);
            columns.ConstantColumn(80);
            columns.ConstantColumn(90);
        });
    }

    private static InvoiceDocumentData SampleData()
    {
        var profile = new BusinessProfile
        {
            Name = "Your Business Name",
            Address = "123 Main St, Your City",
            Email = "billing@yourbusiness.com",
            Phone = "(555) 555-1234",
            PaymentTermsList = ["Net 30"],
        };
        var customer = new Customer
        {
            Name = "Sample Client Inc.",
            Address = "456 Commerce Ave, Their City",
            Email = "accounts@client.com",
            PaymentTerms = "Net 30",
        };
        var invoice = new Invoice
        {
            Number = "00042",
            InvoiceDate = DateOnly.FromDateTime(DateTime.Today),
            Lines =
            {
                new InvoiceLine { Description = "Backend API development" },
                new InvoiceLine { Description = "Nov 03 – Endpoint work (01:30)", Quantity = 12.5m, UnitPrice = 85m, Level = 1 },
                new InvoiceLine { Description = "Bug fixes and code review", Quantity = 4m, UnitPrice = 85m },
            },
        };
        var totals = InvoiceTotalsCalculator.Calculate(invoice.Lines,
        [
            new InvoiceTax { Name = "HST", Rate = 0.13m, Registration = "RT0001", Amount = 0m },
        ]);
        return new InvoiceDocumentData(profile, customer, invoice, totals);
    }
}