using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

public static partial class InvoiceReport
{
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
                    AppendLineRow(table, computed, c => c.Padding(4), bordered: true, cellPadding: 4);
            });

            column.Item().PaddingTop(10).Table(table =>
            {
                LineTableColumns(table);
                TotalsSummaryRows(table, data, new GrandTotalStyle(PaddingTop: 2, FontSize: 11, Bold: true, PaddingHorizontal: 4), cellPadding: 4);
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
}