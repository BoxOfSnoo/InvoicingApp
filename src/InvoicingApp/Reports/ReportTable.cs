using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

/// <summary>Shared header and row rendering for the report PDFs: money columns right-aligned,
/// the totals row emphasized when present. Column widths stay with each report.</summary>
internal static class ReportTable
{
    public static void Write(TableDescriptor table, ReportResult report)
    {
        table.Header(header =>
        {
            foreach (var col in report.Columns)
            {
                IContainer cell = header.Cell();
                if (col.IsMoney) cell = cell.AlignRight();
                cell.Text(col.Header).Bold();
            }
        });
        foreach (var cells in report.Rows)
        {
            var isTotals = report.HasTotalsRow && ReferenceEquals(cells, report.Rows[^1]);
            for (int c = 0; c < report.Columns.Count; c++)
            {
                var value = c < cells.Count ? cells[c] : "";
                var text = report.Columns[c].IsMoney
                    ? table.Cell().AlignRight().Text(value is decimal money ? CurrencyText.Format(money) : value.ToString() ?? "")
                    : table.Cell().Text(value.ToString() ?? "");
                if (isTotals) text = text.Bold();
            }
        }
    }
}