using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

public static partial class InvoiceReport
{
    // --- Theme 2: Modern Accent — colored header band, striped rows, tinted total. ---

    private static void ComposeModernAccent(PageDescriptor page, InvoiceDocumentData data)
    {
        page.Margin(32);
        page.DefaultTextStyle(x => x.FontSize(10));
        page.Content().Column(column =>
        {
            ColoredHeaderBand(column, data,
                background: Colors.Blue.Accent1, bandPadding: 16, nameFontSize: 18, addressFontColor: Colors.White,
                numberPrefix: "Invoice ", numberDraftFallback: "(draft)", numberFontSize: 16, numberIsBold: false, numberFontColor: Colors.White);

            column.Item().PaddingVertical(12).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    BilledToItems(c, data);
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
                    AppendLineRow(table, computed, c => c.PaddingVertical(3), index: index, stripe: Colors.Grey.Lighten5, cellPadding: 5);
            });

            column.Item().PaddingTop(14).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, new GrandTotalStyle(PaddingTop: 6, FontSize: 12, Bold: true, Background: Colors.Grey.Lighten2, PaddingVertical: 8, PaddingHorizontal: 5), cellPadding: 5, rowPaddingVertical: 3, overlineColor: Colors.Grey.Lighten2);
            });

            FooterNotes(column.Item().PaddingTop(14), data);
        });
    }
}