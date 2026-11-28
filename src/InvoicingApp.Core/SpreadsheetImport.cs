using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using CsvHelper;

namespace InvoicingApp.Core;

public sealed record ImportRow(int Number, IReadOnlyList<string?> Cells);
public sealed record ImportPreview(IReadOnlyList<string> Headers, IReadOnlyList<ImportRow> Rows);

/// <summary>Column indexes into ImportPreview.Headers; -1 means unmapped.</summary>
public sealed record ColumnMapping(int Description = -1, int Quantity = -1, int UnitPrice = -1)
{
    /// <summary>Header-name inference; first match wins, case-insensitive substring.</summary>
    public static ColumnMapping Suggest(IReadOnlyList<string> headers)
    {
        int Find(params string[] keywords) =>
            Enumerable.Range(0, headers.Count).FirstOrDefault(
                i => keywords.Any(k => headers[i].Contains(k, StringComparison.OrdinalIgnoreCase)), -1);
        return new ColumnMapping(
            Find("desc", "task", "job"),
            Find("hour", "qty", "quantity", "time"),
            Find("rate", "price", "amount"));
    }
}

public static class SpreadsheetReader
{
    public static ImportPreview Read(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".xlsx" => ReadXlsx(path),
            ".csv" => ReadCsv(path),
            _ => throw new NotSupportedException($"Unsupported file type: {Path.GetExtension(path)}"),
        };

    private static ImportPreview ReadXlsx(string path)
    {
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheets.First();
        var used = sheet.RangeUsed() ?? throw new InvalidOperationException("The sheet is empty.");
        var headers = used.FirstRow().Cells().Select(c => c.GetString()).ToList();
        var rows = new List<ImportRow>();
        foreach (var row in used.Rows().Skip(1))
            rows.Add(new ImportRow(row.RowNumber(), row.Cells(1, headers.Count).Select(c => c.GetString()).ToList()));
        return new ImportPreview(headers, rows);
    }

    private static ImportPreview ReadCsv(string path)
    {
        // CsvHelper v34: factory + options object, no Configuration namespace.
        using var csv = CsvReader.FromFile(path, new CsvReaderOptions { SkipEmptyLines = true });
        // CsvHelper v34 ReadHeader() returns void; a headerless/empty file leaves Headers null,
        // which the mapping step reports as a missing description column.
        csv.ReadHeader();
        var headers = csv.Headers is string[] present ? present.ToList() : [];
        var rows = new List<ImportRow>();
        while (csv.Read())
            rows.Add(new ImportRow(rows.Count + 2,
                Enumerable.Range(0, headers.Count).Select(csv.GetStringOrNull).ToList()));
        return new ImportPreview(headers, rows);
    }
}

public static class InvoiceImporter
{
    /// <summary>Validates every row; invalid rows are reported with reasons and skipped.
    /// Unmapped quantity defaults to 1, unmapped unit price to 0 (set the rate per line after import).</summary>
    public static (IReadOnlyList<InvoiceLine> Lines, IReadOnlyList<string> Errors) Import(
        ImportPreview preview, ColumnMapping mapping)
    {
        if (mapping.Description < 0)
            return ([], ["Map a description column before importing."]);

        var lines = new List<InvoiceLine>();
        var errors = new List<string>();
        foreach (var row in preview.Rows)
        {
            string? Cell(int index) => index >= 0 && index < row.Cells.Count ? row.Cells[index] : null;
            var description = Cell(mapping.Description)?.Trim();
            if (string.IsNullOrWhiteSpace(description))
            {
                errors.Add($"Row {row.Number}: description is empty.");
                continue;
            }

            var quantity = 1m;
            if (mapping.Quantity >= 0
                && !TryDecimal(Cell(mapping.Quantity), out quantity))
            {
                errors.Add($"Row {row.Number}: quantity is not a number.");
                continue;
            }

            var unitPrice = 0m;
            if (mapping.UnitPrice >= 0
                && !TryDecimal(Cell(mapping.UnitPrice), out unitPrice))
            {
                errors.Add($"Row {row.Number}: unit price is not a number.");
                continue;
            }

            lines.Add(new InvoiceLine { Description = description, Quantity = quantity, UnitPrice = unitPrice });
        }

        return (lines, errors);
    }

    private static bool TryDecimal(string? text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value)
        || decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value);
}
