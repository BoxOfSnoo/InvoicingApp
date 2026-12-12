using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using InvoicingApp.Core;

namespace InvoicingApp.Exports;

/// <summary>Generic tabular writers shared by all reports. Money cells become numeric
/// Excel cells with the locale currency format and plain numbers in CSV.</summary>
public static class ReportFileWriters
{
    public static void WriteExcel(ReportResult result, string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Report");
        sheet.Cell(1, 1).Value = result.Title;
        int row = 3;

        for (int c = 0; c < result.Columns.Count; c++)
        {
            var headerCell = sheet.Cell(row, c + 1);
            headerCell.Value = result.Columns[c].Header;
            // Numeric columns right-align contents and headers.
            if (result.Columns[c].IsMoney)
                headerCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }
        row++;

        foreach (var cells in result.Rows)
        {
            var isTotals = result.HasTotalsRow && ReferenceEquals(cells, result.Rows[^1]);
            for (int c = 0; c < result.Columns.Count; c++)
            {
                var cell = sheet.Cell(row, c + 1);
                var value = c < cells.Count ? cells[c] : "";
                if (value is decimal money && result.Columns[c].IsMoney)
                {
                    cell.Value = money;
                    cell.Style.NumberFormat.Format = CurrencyText.ExcelCurrencyFormat;
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                }
                else
                {
                    // No formula guard needed: ClosedXML stores strings starting with
                    // = + - @ as literal text, never as formulas (verified by test).
                    cell.Value = value?.ToString() ?? "";
                }

                if (isTotals) cell.Style.Font.Bold = true;
            }

            row++;
        }

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
    }

    public static void WriteCsv(ReportResult result, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Field(result.Title));
        sb.AppendLine(string.Join(",", result.Columns.Select(c => Field(c.Header))));
        foreach (var cells in result.Rows)
            sb.AppendLine(string.Join(",", result.Columns.Select((column, c) =>
            {
                var value = c < cells.Count ? cells[c] : "";
                return Field(value is decimal money && column.IsMoney
                    ? money.ToString("N2", CultureInfo.InvariantCulture)
                    : Guard(value?.ToString() ?? ""));
            })));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    // Excel also interprets these leading characters as formulas when a CSV is opened.
    private static string Guard(string value) =>
        IsFormulaLike(value) ? "'" + value : value;

    private static bool IsFormulaLike(string? value) =>
        value is { Length: > 0 } text && text[0] is ('=' or '+' or '-' or '@');

    private static string Field(string value)
    {
        var quote = value.Contains(',') || value.Contains('"') || value.Contains('\n');
        return quote ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
