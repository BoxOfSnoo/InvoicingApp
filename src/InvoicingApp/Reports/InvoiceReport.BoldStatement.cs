using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

public static partial class InvoiceReport
{
    // --- Theme 4: Bold Statement — dark band, big number, amber accents. ---

    private static void ComposeBoldStatement(PageDescriptor page, InvoiceDocumentData data)
    {
        page.Margin(28);
        page.DefaultTextStyle(x => x.FontSize(10));
        page.Content().Column(column =>
        {
            ColoredHeaderBand(column, data,
                background: Colors.Grey.Darken4, bandPadding: 20, nameFontSize: 20, addressFontColor: Colors.Grey.Lighten2,
                numberPrefix: "", numberDraftFallback: "DRAFT", numberFontSize: 26, numberIsBold: true, numberFontColor: Colors.Amber.Accent2);

            column.Item().PaddingVertical(12).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    BilledToItems(c, data, mergeAddressAndEmail: true);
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
                    AppendLineRow(table, computed, c => c.Padding(4), index: index, stripe: Colors.Grey.Lighten4, cellPadding: 6);
            });

            column.Item().PaddingTop(14).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, new GrandTotalStyle(PaddingTop: 8, FontSize: 13, Bold: true, Background: Colors.Grey.Darken4, PaddingVertical: 12, PaddingHorizontal: 6, LabelColor: Colors.White, ValueColor: Colors.Amber.Accent2), cellPadding: 6);
            });

            FooterNotes(column.Item().PaddingTop(14), data);
        });
    }
}