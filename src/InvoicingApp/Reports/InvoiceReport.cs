using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

/// <summary>Renders a single invoice to PDF in one of the selectable themes (see AppSettings.InvoiceThemes).</summary>
public static class InvoiceReport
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

    /// <summary>Subtotal and per-tax rows of the totals block, aligned to the line table's last two columns.
    /// cellPadding matches the line rows' horizontal padding so the right edges line up.</summary>
    private static void TotalsSummaryRows(TableDescriptor table, InvoiceDocumentData data, string? labelColor = null, float cellPadding = 0)
    {
        void Row(string label, decimal amount)
        {
            table.Cell();
            table.Cell();
            var span = table.Cell().PaddingHorizontal(cellPadding).AlignRight().Text(label);
            if (labelColor is not null)
                span.FontColor(labelColor);
            table.Cell().PaddingHorizontal(cellPadding).AlignRight().Text(Money(amount));
        }

        Row("Subtotal", data.Totals.Subtotal);
        foreach (var tax in data.Totals.Taxes)
            Row(InvoiceDocumentData.TaxLabel(tax), tax.Amount);
    }

    // --- Theme 1: Classic Minimal — hairlines, quiet grey labels, accountant look. ---

    private static void ComposeClassicMinimal(PageDescriptor page, InvoiceDocumentData data)
    {
        page.Margin(40);
        page.DefaultTextStyle(x => x.FontSize(10));
        page.Content().PaddingVertical(16).Column(column =>
        {
            column.Spacing(10);
            column.Item().Text(data.Profile.Name).FontSize(20).Bold();
            column.Item().Text(t =>
            {
                t.Span(data.Profile.Address).FontColor(Colors.Grey.Darken1);
                t.Span($"   {data.Profile.Email}  {data.Profile.Phone}").FontColor(Colors.Grey.Darken1);
            });
            column.Item().PaddingTop(6).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);

            column.Item().PaddingTop(8).Row(row =>
            {
                row.RelativeItem().Text($"INVOICE {data.Invoice.Number ?? "(draft)"}").FontSize(15).Bold();
                row.RelativeItem().AlignRight().Text($"Date: {data.Invoice.InvoiceDate:yyyy-MM-dd}")
                    .FontColor(Colors.Grey.Darken1);
            });
            if (data.Invoice.PaymentDate is { } paid)
                column.Item().AlignRight().Text($"Paid: {paid:yyyy-MM-dd}").FontColor(Colors.Grey.Darken1);
            if (data.PaymentTermsText != "")
                column.Item().AlignRight().Text($"Payment terms: {data.PaymentTermsText}").FontColor(Colors.Grey.Darken1);

            column.Item().PaddingTop(6).Text("BILLED TO").FontSize(8).FontColor(Colors.Grey.Darken2);
            column.Item().Text(data.Customer.Name).SemiBold();
            column.Item().Text(data.Customer.Address).FontColor(Colors.Grey.Darken1);
            column.Item().Text(data.Customer.Email).FontColor(Colors.Grey.Darken1);

            column.Item().PaddingTop(10).Table(table =>
            {
                LineTableColumns(table);
                table.Header(header =>
                {
                    foreach (var label in new[] { "Description", "Qty", "Unit price", "Total" })
                    {
                        IContainer cell = header.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).PaddingBottom(4);
                        if (label != "Description") cell = cell.AlignRight();
                        cell.Text(label).FontSize(8).FontColor(Colors.Grey.Darken2);
                    }
                });
                foreach (var computed in InvoiceLineHierarchy.Compute(data.Invoice.Lines))
                {
                    var line = computed.Line;
                    if (line.Kind == LineKind.Note)
                    {
                        AppendNoteRow(table, computed);
                        continue;
                    }

                    if (line.Kind == LineKind.Subtotal)
                    {
                        AppendSubtotalRow(table, computed);
                        continue;
                    }

                    if (computed.Level > 0)
                    {
                        AppendChildRow(table, computed);
                        continue;
                    }

                    var description = table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten4).PaddingVertical(3)
                        .Text(line.DisplayText);
                    if (computed.IsSummary)
                        description.SemiBold();
                    table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten4).PaddingVertical(3)
                        .AlignRight().Text(Number(computed.Quantity));
                    table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten4).PaddingVertical(3)
                        .AlignRight().Text(Money(computed.UnitPrice));
                    table.Cell().BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten4).PaddingVertical(3)
                        .AlignRight().Text(Money(computed.Total));
                }
            });

            column.Item().PaddingTop(12).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data);
                table.Cell(); table.Cell();
                table.Cell().PaddingTop(4).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                table.Cell().PaddingTop(4).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                table.Cell(); table.Cell();
                table.Cell().PaddingTop(4).AlignRight().Text("Total").FontSize(12).Bold();
                table.Cell().PaddingTop(4).AlignRight().Text(Money(data.Totals.GrandTotal)).FontSize(12).Bold();
            });

            FooterNotes(column.Item().PaddingTop(14), data);
        });
    }

    // --- Theme 2: Modern Accent — colored header band, striped rows, tinted total. ---

    private static void ComposeModernAccent(PageDescriptor page, InvoiceDocumentData data)
    {
        page.Margin(32);
        page.DefaultTextStyle(x => x.FontSize(10));
        page.Content().Column(column =>
        {
            column.Item().Background(Colors.Blue.Accent1).Padding(16).Row(band =>
            {
                band.RelativeItem().Column(c =>
                {
                    c.Item().Text(data.Profile.Name).FontSize(18).Bold().FontColor(Colors.White);
                    c.Item().Text(data.Profile.Address).FontSize(10).FontColor(Colors.White);
                });
                band.RelativeItem().AlignRight().Text($"Invoice {data.Invoice.Number ?? "(draft)"}")
                    .FontSize(16).FontColor(Colors.White);
            });

            column.Item().PaddingVertical(12).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text("BILLED TO").FontSize(8).FontColor(Colors.Grey.Darken2);
                    c.Item().Text(data.Customer.Name).SemiBold();
                    c.Item().Text(data.Customer.Address).FontColor(Colors.Grey.Darken1);
                    c.Item().Text(data.Customer.Email).FontColor(Colors.Grey.Darken1);
                });
                row.RelativeItem().Column(c =>
                {
                    c.Item().AlignRight().Text($"Date: {data.Invoice.InvoiceDate:yyyy-MM-dd}").FontColor(Colors.Grey.Darken1);
                    if (data.Invoice.PaymentDate is { } paid)
                        c.Item().AlignRight().Text($"Paid: {paid:yyyy-MM-dd}").FontColor(Colors.Grey.Darken1);
                    if (data.PaymentTermsText != "")
                        c.Item().AlignRight().Text($"Payment terms: {data.PaymentTermsText}").FontColor(Colors.Grey.Darken1);
                });
            });

            column.Item().Table(table =>
            {
                LineTableColumns(table);
                table.Header(header =>
                {
                    foreach (var label in new[] { "Description", "Qty", "Unit price", "Total" })
                    {
                        IContainer cell = header.Cell().Background(Colors.Grey.Lighten3).Padding(5);
                        if (label != "Description") cell = cell.AlignRight();
                        cell.Text(label).FontSize(8).SemiBold();
                    }
                });
                foreach (var (computed, index) in InvoiceLineHierarchy.Compute(data.Invoice.Lines).Select((c, i) => (c, i)))
                {
                    var line = computed.Line;
                    var background = index % 2 == 1 ? Colors.Grey.Lighten5 : Colors.White;
                    if (line.Kind == LineKind.Note)
                    {
                        AppendNoteRow(table, computed, background, cellPadding: 5);
                        continue;
                    }

                    if (line.Kind == LineKind.Subtotal)
                    {
                        AppendSubtotalRow(table, computed, background, cellPadding: 5);
                        continue;
                    }

                    if (line.Level > 0)
                    {
                        AppendChildRow(table, computed, background, cellPadding: 5);
                        continue;
                    }

                    var description = table.Cell().Background(background).Padding(5).Text(line.DisplayText);
                    if (computed.IsSummary)
                        description.SemiBold();
                    table.Cell().Background(background).Padding(5).AlignRight().Text(Number(computed.Quantity));
                    table.Cell().Background(background).Padding(5).AlignRight().Text(Money(computed.UnitPrice));
                    table.Cell().Background(background).Padding(5).AlignRight().Text(Money(computed.Total));
                }
            });

            column.Item().PaddingTop(14).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, cellPadding: 5);
                table.Cell(); table.Cell();
                table.Cell().PaddingTop(6).Background(Colors.Grey.Lighten2).PaddingVertical(8).PaddingHorizontal(5).AlignRight().Text("Total").Bold().FontSize(12);
                table.Cell().PaddingTop(6).Background(Colors.Grey.Lighten2).PaddingVertical(8).PaddingHorizontal(5).AlignRight().Text(Money(data.Totals.GrandTotal)).Bold().FontSize(12);
            });

            FooterNotes(column.Item().PaddingTop(14), data);
        });
    }

    // --- Theme 3: Elegant Boutique — centered wordmark, generous whitespace, hairlines. ---

    private static void ComposeElegantBoutique(PageDescriptor page, InvoiceDocumentData data)
    {
        page.Margin(56);
        page.DefaultTextStyle(x => x.FontSize(10));
        page.Content().PaddingVertical(24).Column(column =>
        {
            column.Spacing(14);
            column.Item().AlignCenter().Text("I N V O I C E").FontSize(15).FontColor(Colors.Grey.Darken2);
            column.Item().AlignCenter().Text(data.Profile.Name).FontSize(20).Bold();
            column.Item().AlignCenter().Text($"{data.Profile.Address}   {data.Profile.Email}")
                .FontColor(Colors.Grey.Darken1);
            column.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);

            column.Item().PaddingTop(6).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text("BILLED TO").FontSize(8).FontColor(Colors.Grey.Darken2);
                    c.Item().Text(data.Customer.Name).SemiBold();
                    c.Item().Text(data.Customer.Address).FontColor(Colors.Grey.Darken1);
                });
                row.RelativeItem().AlignRight().Column(c =>
                {
                    c.Item().Text(data.Invoice.Number ?? "(draft)").FontSize(13).SemiBold();
                    c.Item().Text($"Date: {data.Invoice.InvoiceDate:yyyy-MM-dd}").FontColor(Colors.Grey.Darken1);
                    if (data.PaymentTermsText != "")
                        c.Item().Text(data.PaymentTermsText).FontColor(Colors.Grey.Darken1);
                });
            });

            column.Item().PaddingTop(10).Table(table =>
            {
                LineTableColumns(table);
                table.Header(header =>
                {
                    foreach (var label in new[] { "Description", "Qty", "Unit price", "Total" })
                    {
                        IContainer cell = header.Cell().PaddingVertical(6);
                        if (label != "Description") cell = cell.AlignRight();
                        cell.Text(label).FontSize(8)
                            .FontColor(Colors.Grey.Darken2).LetterSpacing(1);
                    }
                });
                foreach (var computed in InvoiceLineHierarchy.Compute(data.Invoice.Lines))
                {
                    var line = computed.Line;
                    if (line.Kind == LineKind.Note)
                    {
                        AppendNoteRow(table, computed);
                        continue;
                    }

                    if (line.Kind == LineKind.Subtotal)
                    {
                        AppendSubtotalRow(table, computed);
                        continue;
                    }

                    if (computed.Level > 0)
                    {
                        AppendChildRow(table, computed);
                        continue;
                    }

                    var description = table.Cell().PaddingVertical(7).Text(line.DisplayText);
                    if (computed.IsSummary)
                        description.SemiBold();
                    table.Cell().PaddingVertical(7).AlignRight().Text(Number(computed.Quantity));
                    table.Cell().PaddingVertical(7).AlignRight().Text(Money(computed.UnitPrice));
                    table.Cell().PaddingVertical(7).AlignRight().Text(Money(computed.Total));
                }
            });
            column.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);

            column.Item().PaddingTop(10).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, Colors.Grey.Darken1);
                table.Cell(); table.Cell();
                table.Cell().PaddingTop(8).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);
                table.Cell().PaddingTop(8).LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);
                table.Cell(); table.Cell();
                table.Cell().PaddingTop(8).AlignRight().Text("Total").FontSize(13);
                table.Cell().PaddingTop(8).AlignRight().Text(Money(data.Totals.GrandTotal)).FontSize(13);
            });

            column.Item().PaddingTop(24).AlignCenter().Column(c =>
            {
                foreach (var line in ElegantBoutiqueFooterLines(data))
                    c.Item().Text(line).FontColor(line == "Thank you for your business."
                        ? Colors.Grey.Darken2
                        : Colors.Grey.Darken1).FontSize(line == "Thank you for your business." ? 9 : 10);
            });
        });
    }

    /// <summary>Centered closing text of the Elegant Boutique theme; registrations are in the page footer.</summary>
    public static IReadOnlyList<string> ElegantBoutiqueFooterLines(InvoiceDocumentData data)
    {
        var lines = new List<string>();
        if (data.Invoice.Notes != "")
            lines.Add(data.Invoice.Notes);
        lines.Add("Thank you for your business.");
        return lines;
    }

    // --- Theme 4: Bold Statement — dark band, big number, amber accents. ---

    private static void ComposeBoldStatement(PageDescriptor page, InvoiceDocumentData data)
    {
        page.Margin(28);
        page.DefaultTextStyle(x => x.FontSize(10));
        page.Content().Column(column =>
        {
            column.Item().Background(Colors.Grey.Darken4).Padding(20).Row(band =>
            {
                band.RelativeItem().Column(c =>
                {
                    c.Item().Text(data.Profile.Name).FontSize(20).Bold().FontColor(Colors.White);
                    c.Item().Text(data.Profile.Address).FontColor(Colors.Grey.Lighten2);
                });
                band.RelativeItem().AlignRight().Text(data.Invoice.Number ?? "DRAFT")
                    .FontSize(26).Bold().FontColor(Colors.Amber.Accent2);
            });

            column.Item().PaddingVertical(12).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text("BILLED TO").FontSize(8).FontColor(Colors.Grey.Darken2);
                    c.Item().Text(data.Customer.Name).SemiBold();
                    c.Item().Text($"{data.Customer.Address}  {data.Customer.Email}").FontColor(Colors.Grey.Darken1);
                });
                row.RelativeItem().AlignRight().Column(c =>
                {
                    c.Item().Text($"Date: {data.Invoice.InvoiceDate:yyyy-MM-dd}").FontColor(Colors.Grey.Darken1);
                    if (data.PaymentTermsText != "")
                        c.Item().Text(data.PaymentTermsText).FontColor(Colors.Grey.Darken1);
                });
            });

            column.Item().Table(table =>
            {
                LineTableColumns(table);
                table.Header(header =>
                {
                    foreach (var label in new[] { "Description", "Qty", "Unit price", "Total" })
                    {
                        IContainer cell = header.Cell().Background(Colors.Grey.Darken3).Padding(6);
                        if (label != "Description") cell = cell.AlignRight();
                        cell.Text(label).FontSize(8).SemiBold().FontColor(Colors.White);
                    }
                });
                foreach (var (computed, index) in InvoiceLineHierarchy.Compute(data.Invoice.Lines).Select((c, i) => (c, i)))
                {
                    var line = computed.Line;
                    var background = index % 2 == 1 ? Colors.Grey.Lighten4 : Colors.White;
                    if (line.Kind == LineKind.Note)
                    {
                        AppendNoteRow(table, computed, background, cellPadding: 6);
                        continue;
                    }

                    if (line.Kind == LineKind.Subtotal)
                    {
                        AppendSubtotalRow(table, computed, background, cellPadding: 6);
                        continue;
                    }

                    if (line.Level > 0)
                    {
                        AppendChildRow(table, computed, background, cellPadding: 6);
                        continue;
                    }

                    var description = table.Cell().Background(background).Padding(6).Text(line.DisplayText);
                    if (computed.IsSummary)
                        description.SemiBold();
                    table.Cell().Background(background).Padding(6).AlignRight().Text(Number(computed.Quantity));
                    table.Cell().Background(background).Padding(6).AlignRight().Text(Money(computed.UnitPrice));
                    table.Cell().Background(background).Padding(6).AlignRight().Text(Money(computed.Total));
                }
            });

            column.Item().PaddingTop(14).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, cellPadding: 6);
                table.Cell(); table.Cell();
                table.Cell().PaddingTop(8).Background(Colors.Grey.Darken4).PaddingVertical(12).PaddingHorizontal(6).AlignRight()
                    .Text("Total").Bold().FontSize(13).FontColor(Colors.White);
                table.Cell().PaddingTop(8).Background(Colors.Grey.Darken4).PaddingVertical(12).PaddingHorizontal(6).AlignRight()
                    .Text(Money(data.Totals.GrandTotal)).Bold().FontSize(13).FontColor(Colors.Amber.Accent2);
            });

            FooterNotes(column.Item().PaddingTop(14), data);
        });
    }

    // --- Theme 5: Compact Pro — tight grid, bordered table, boxed footer. ---

    private static void ComposeCompactPro(PageDescriptor page, InvoiceDocumentData data)
    {
        page.Margin(28);
        page.DefaultTextStyle(x => x.FontSize(9));
        page.Content().PaddingVertical(10).Column(column =>
        {
            column.Spacing(8);
            column.Item().Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Text(data.Profile.Name).FontSize(14).Bold();
                    c.Item().Text($"{data.Profile.Address}  {data.Profile.Email}  {data.Profile.Phone}")
                        .FontColor(Colors.Grey.Darken1);
                });
                row.RelativeItem().AlignRight().Column(c =>
                {
                    c.Item().Text($"Invoice {data.Invoice.Number ?? "(draft)"}").FontSize(12).Bold();
                    c.Item().Text($"Date: {data.Invoice.InvoiceDate:yyyy-MM-dd}");
                    if (data.Invoice.PaymentDate is { } paid)
                        c.Item().Text($"Paid: {paid:yyyy-MM-dd}");
                });
            });
            column.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

            column.Item().Text("Billed to").SemiBold().FontColor(Colors.Grey.Darken1);
            column.Item().Text($"{data.Customer.Name}  {data.Customer.Address}  {data.Customer.Email}");

            column.Item().Table(table =>
            {
                LineTableColumns(table);
                table.Header(header =>
                {
                    foreach (var label in new[] { "Description", "Qty", "Unit price", "Total" })
                    {
                        IContainer cell = header.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2)
                            .Background(Colors.Grey.Lighten2).Padding(4);
                        if (label != "Description") cell = cell.AlignRight();
                        cell.Text(label).SemiBold();
                    }
                });
                foreach (var computed in InvoiceLineHierarchy.Compute(data.Invoice.Lines))
                {
                    var line = computed.Line;
                    if (line.Kind == LineKind.Note)
                    {
                        AppendNoteRow(table, computed, bordered: true, cellPadding: 4);
                        continue;
                    }

                    if (line.Kind == LineKind.Subtotal)
                    {
                        AppendSubtotalRow(table, computed, bordered: true, cellPadding: 4);
                        continue;
                    }

                    if (computed.Level > 0)
                    {
                        AppendChildRow(table, computed, bordered: true, cellPadding: 4);
                        continue;
                    }

                    var description = table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(line.DisplayText);
                    if (computed.IsSummary)
                        description.SemiBold();
                    table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(Number(computed.Quantity));
                    table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(Money(computed.UnitPrice));
                    table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(Money(computed.Total));
                }
            });

            column.Item().PaddingTop(10).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, cellPadding: 4);
                table.Cell(); table.Cell();
                table.Cell().PaddingTop(2).PaddingHorizontal(4).AlignRight().Text("Total").Bold().FontSize(11);
                table.Cell().PaddingTop(2).PaddingHorizontal(4).AlignRight().Text(Money(data.Totals.GrandTotal)).Bold().FontSize(11);
            });

            column.Item().PaddingTop(12).Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(footer =>
            {
                if (data.PaymentTermsText != "")
                    footer.Item().Text($"Payment terms: {data.PaymentTermsText}");
                if (data.Invoice.Notes != "")
                    footer.Item().Text($"Notes: {data.Invoice.Notes}");
            });
        });
    }

    /// <summary>Child line row: indented description plus qty — the rate is represented by the summary line, the amount rolls into it, so no price or total.</summary>
    private static void AppendChildRow(TableDescriptor table, ComputedLine computed, Color? background = null, bool bordered = false, float cellPadding = 0)
    {
        var line = computed.Line;
        IContainer Cell()
        {
            var c = bordered ? table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2) : table.Cell();
            return (background is { } bg ? c.Background(bg) : c).PaddingHorizontal(cellPadding);
        }

        Cell().PaddingVertical(1).PaddingLeft(12 + computed.Level * 10).Text(line.DisplayText)
            .FontSize(8).FontColor(Colors.Grey.Darken1);
        Cell().PaddingVertical(1).AlignRight().Text(Number(computed.Quantity)).FontSize(8).FontColor(Colors.Grey.Darken1);
        Cell();
        Cell();
    }

    /// <summary>Note row: an italic grey comment — no qty, rate or total.</summary>
    private static void AppendNoteRow(TableDescriptor table, ComputedLine computed, Color? background = null, bool bordered = false, float cellPadding = 0)
    {
        var line = computed.Line;
        IContainer Cell()
        {
            var c = bordered ? table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2) : table.Cell();
            return (background is { } bg ? c.Background(bg) : c).PaddingHorizontal(cellPadding);
        }

        Cell().PaddingVertical(1).PaddingLeft(12 + computed.Level * 10).Text(line.DisplayText)
            .FontSize(8).Italic().FontColor(Colors.Grey.Darken1);
        Cell();
        Cell();
        Cell();
    }

    /// <summary>Subtotal row: running total of the main lines above, drawn with an overline (top border).</summary>
    private static void AppendSubtotalRow(TableDescriptor table, ComputedLine computed, Color? background = null, bool bordered = false, float cellPadding = 0)
    {
        var line = computed.Line;
        IContainer Cell()
        {
            var c = bordered ? table.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2) : table.Cell();
            return (background is { } bg ? c.Background(bg) : c).PaddingHorizontal(cellPadding);
        }

        Cell();
        Cell();
        Cell().BorderTop(0.75f).BorderColor(Colors.Grey.Lighten1).PaddingTop(3).AlignRight()
            .Text(line.Description == "" ? "Subtotal" : line.Description).SemiBold();
        Cell().BorderTop(0.75f).BorderColor(Colors.Grey.Lighten1).PaddingTop(3).AlignRight()
            .Text(Money(computed.Total)).Bold();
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
            Number = "Invoice00042",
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
