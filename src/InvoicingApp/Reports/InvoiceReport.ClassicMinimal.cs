using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

public static partial class InvoiceReport
{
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
                row.RelativeItem().Text(DisplayNumber(data.Invoice.Number, "(draft)")).FontSize(15).Bold();
                row.RelativeItem().AlignRight().Text($"Date: {data.Invoice.InvoiceDate:yyyy-MM-dd}")
                    .FontColor(Colors.Grey.Darken1);
            });
            if (data.Invoice.PaymentDate is { } paid)
                column.Item().AlignRight().Text($"Paid: {paid:yyyy-MM-dd}").FontColor(Colors.Grey.Darken1);
            if (data.PaymentTermsText != "")
                column.Item().AlignRight().Text($"Payment terms: {data.PaymentTermsText}").FontColor(Colors.Grey.Darken1);

            BilledToItems(column, data, labelPaddingTop: 6);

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
                    AppendLineRow(table, computed, c => c.BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten4).PaddingVertical(3));
            });

            column.Item().PaddingTop(12).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, new GrandTotalStyle(PaddingTop: 4, FontSize: 12, Bold: true, SeparatorColor: Colors.Grey.Lighten1));
            });

            FooterNotes(column.Item().PaddingTop(14), data);
        });
    }
}