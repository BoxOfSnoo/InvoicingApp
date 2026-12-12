using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ClosedXML.Excel;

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

/// <summary>Field-to-column indexes for pasted clipboard data; -1 means unmapped.</summary>
public sealed record PasteMapping(int Date = -1, int Reference = -1, int Description = -1, int Amount = -1)
{
    /// <summary>The default positional layout: date, reference, description, optional amount.</summary>
    public static PasteMapping Positional(int columnCount) =>
        new(0, 1, 2, columnCount >= 4 ? 3 : -1);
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
        var records = ReadCsvRecords(ReadCsvFileText(path));
        // A headerless/empty file produces no records, so headers stay empty —
        // the mapping step reports the missing description column.
        var headers = records.Count > 0 ? records[0].Select(c => c ?? "").ToList() : [];
        var rows = new List<ImportRow>();
        foreach (var record in records.Skip(1))
            rows.Add(new ImportRow(rows.Count + 2,
                Enumerable.Range(0, headers.Count).Select(i => i < record.Count ? record[i] : null).ToList()));
        return new ImportPreview(headers, rows);
    }

    // Quote-aware CSV records: embedded commas/newlines inside "...", "" as an
    // escaped quote. Zero-length lines are skipped; an empty field is "" and a
    // short row is padded with nulls by the caller.
    private static List<List<string?>> ReadCsvRecords(string text)
    {
        var records = new List<List<string?>>();
        var fields = new List<string?>();
        var cell = new System.Text.StringBuilder();
        var quoted = false;
        var lineStart = 0;

        void EndCell()
        {
            fields.Add(cell.ToString());
            cell.Clear();
        }
        void EndRow(int lineEnd)
        {
            EndCell();
            if (lineEnd > lineStart) records.Add(fields.ToList());
            fields = [];
            lineStart = lineEnd + 1;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') EndCell();
            else if (c == '\r') { }
            else if (c == '\n') EndRow(i);
            else cell.Append(c);
        }
        if (quoted || cell.Length > 0 || fields.Count > 0) EndRow(text.Length);
        return records;
    }

    // Naive UTF-8 decoding mangles Excel's ANSI CSVs (Windows-1252), so the
    // encoding is detected here: strict UTF-8 when the bytes are valid UTF-8 (a
    // UTF-8 BOM decodes to a leading U+FEFF, which is trimmed), otherwise
    // Windows-1252 — Latin-1 for the rest plus the 0x80-0x9F punctuation map.
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);

    // Windows-1252 bytes 0x80-0x9F that differ from Latin-1's control characters.
    private static readonly Dictionary<byte, char> Cp1252Punctuation = new()
    {
        [0x80] = '\u20AC', [0x82] = '\u201A', [0x83] = '\u0192', [0x84] = '\u201E',
        [0x85] = '\u2026', [0x86] = '\u2020', [0x87] = '\u2021', [0x88] = '\u02C6',
        [0x89] = '\u2030', [0x8A] = '\u0160', [0x8B] = '\u2039', [0x8C] = '\u0152',
        [0x8E] = '\u017D', [0x91] = '\u2018', [0x92] = '\u2019', [0x93] = '\u201C',
        [0x94] = '\u201D', [0x95] = '\u2022', [0x96] = '\u2013', [0x97] = '\u2014',
        [0x98] = '\u02DC', [0x99] = '\u2122', [0x9A] = '\u0161', [0x9B] = '\u203A',
        [0x9C] = '\u0153', [0x9E] = '\u017E', [0x9F] = '\u0178',
    };

    private static string ReadCsvFileText(string path)
    {
        var bytes = File.ReadAllBytes(path);
        string text;
        try
        {
            text = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            var sb = new System.Text.StringBuilder(bytes.Length);
            foreach (var b in bytes)
                sb.Append(b is >= 0x80 and <= 0x9F && Cp1252Punctuation.TryGetValue(b, out var c) ? c : (char)b);
            text = sb.ToString();
        }
        return text.TrimStart('\uFEFF');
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

public static class ClipboardParser
{
    /// <summary>Parses tab-separated clipboard text the way Excel writes it:
    /// cells joined by tabs, rows by newlines, cells containing tabs or newlines
    /// wrapped in double quotes with "" as an escaped quote.</summary>
    public static ImportPreview Read(string text)
    {
        var rows = new List<ImportRow>();
        var cells = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        var rowHasContent = false;
        void EndCell()
        {
            cells.Add(current.ToString().Trim());
            if (cells[^1].Length > 0) rowHasContent = true;
            current.Clear();
        }
        void EndRow()
        {
            EndCell();
            if (rowHasContent)
                rows.Add(new ImportRow(rows.Count + 1, cells));
            cells = [];
            rowHasContent = false;
        }
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { current.Append('"'); i++; }
                    else quoted = false;
                }
                else current.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == '\t') EndCell();
            else if (c == '\r') { }
            else if (c == '\n') EndRow();
            else current.Append(c);
        }
        if (quoted || current.Length > 0 || cells.Count > 0) EndRow();

        var columnCount = 0;
        foreach (var row in rows) columnCount = Math.Max(columnCount, row.Cells.Count);
        var headers = new List<string>();
        for (var i = 0; i < columnCount; i++) headers.Add($"Column {i + 1}");
        return new ImportPreview(headers, rows);
    }

    /// <summary>True when the positional layout fits and no picker is needed:
    /// at most four columns and the example row's date and amount cells parse.</summary>
    public static bool FitsPositional(ImportPreview preview)
    {
        if (preview.Headers.Count > 4) return false;
        if (preview.Rows.Count == 0) return true;
        var mapping = PasteMapping.Positional(preview.Headers.Count);
        var example = preview.Rows[0];
        string? Cell(int index) => index >= 0 && index < example.Cells.Count ? example.Cells[index] : null;
        // Empty or missing cells fall back at import (empty date, price 0); only
        // non-empty cells that fail to parse suggest a shifted layout.
        if (mapping.Date >= 0 && !string.IsNullOrWhiteSpace(Cell(mapping.Date))
            && !TryDate(Cell(mapping.Date), out _)) return false;
        if (mapping.Amount >= 0 && !string.IsNullOrWhiteSpace(Cell(mapping.Amount))
            && !TryAmount(Cell(mapping.Amount), out _)) return false;
        return true;
    }

    /// <summary>Date parse: current culture first (matches what the user sees), then invariant.</summary>
    public static bool TryDate(string? text, out DateOnly? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        if (DateOnly.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var parsed)
            || DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
        {
            value = parsed;
            return true;
        }
        return false;
    }

    /// <summary>Amount parse tolerating currency symbols: keep digits, separators, sign.</summary>
    public static bool TryAmount(string? text, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(text)) { value = 0m; return false; }
        var filtered = new System.Text.StringBuilder();
        foreach (var c in text.Trim())
            if (char.IsDigit(c) || c is '.' or ',' or '-' or '+') filtered.Append(c);
        return decimal.TryParse(filtered.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(filtered.ToString(), NumberStyles.Number, CultureInfo.CurrentCulture, out value);
    }
}

public static class PasteImporter
{
    /// <summary>Imports parsed clipboard rows under a mapping. Quantity is always 1;
    /// unmapped or absent amount leaves the unit price at 0. A mapped date cell that
    /// won't parse keeps its raw text in the description (date stays empty) so no
    /// content is lost.</summary>
    public static (IReadOnlyList<InvoiceLine> Lines, IReadOnlyList<string> Errors) Import(
        ImportPreview preview, PasteMapping mapping)
    {
        if (mapping.Description < 0)
            return ([], ["Map a description column before importing."]);

        var lines = new List<InvoiceLine>();
        var errors = new List<string>();
        foreach (var row in preview.Rows)
        {
            string? Cell(int index) => index >= 0 && index < row.Cells.Count ? row.Cells[index]?.Trim() : null;
            var description = Cell(mapping.Description) ?? "";
            var reference = mapping.Reference >= 0 ? Cell(mapping.Reference) ?? "" : "";
            var rawDate = mapping.Date >= 0 ? Cell(mapping.Date) ?? "" : "";

            var date = (DateOnly?)null;
            if (rawDate.Length > 0 && !ClipboardParser.TryDate(rawDate, out date))
            {
                // Not a date: keep the raw text where it stays visible instead of dropping it.
                var head = rawDate;
                if (reference.Length > 0 || description.Length > 0) head += " – ";
                head += reference.Length > 0 && description.Length > 0 ? $"{reference} {description}" : reference + description;
                reference = "";
                description = head;
            }

            if (string.IsNullOrWhiteSpace(description))
            {
                errors.Add($"Row {row.Number}: description is empty.");
                continue;
            }

            var unitPrice = 0m;
            var amount = mapping.Amount >= 0 ? Cell(mapping.Amount) : null;
            if (amount is { Length: > 0 } && !ClipboardParser.TryAmount(amount, out unitPrice))
            {
                errors.Add($"Row {row.Number}: amount is not a number.");
                continue;
            }

            lines.Add(new InvoiceLine
            {
                Date = date,
                Ref = reference,
                Description = description,
                Quantity = 1m,
                UnitPrice = unitPrice,
            });
        }
        return (lines, errors);
    }
}
