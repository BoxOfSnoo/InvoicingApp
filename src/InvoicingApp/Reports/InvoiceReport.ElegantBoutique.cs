using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

public static partial class InvoiceReport
{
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
                    BilledToItems(c, data, includeEmail: false);
                });
                row.RelativeItem().AlignRight().Column(c =>
                {
                    c.Item().Text(DisplayNumber(data.Invoice.Number, "(draft)")).FontSize(13).SemiBold();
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
                    AppendLineRow(table, computed, c => c.PaddingVertical(5));
            });
            column.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten2);

            column.Item().PaddingTop(10).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, new GrandTotalStyle(PaddingTop: 8, FontSize: 13, Bold: false, SeparatorColor: Colors.Grey.Lighten2), labelColor: Colors.Grey.Darken1);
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
}