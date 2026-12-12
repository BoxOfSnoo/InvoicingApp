using System;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using InvoicingApp.Core;
using Xunit;

namespace InvoicingApp.Tests;

public class SpreadsheetImportTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("import-").FullName;

    private string Xlsx(string name, string[] headers, params string?[][] rows)
    {
        var path = Path.Combine(_dir, name);
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Jobs");
        for (int c = 0; c < headers.Length; c++)
            sheet.Cell(1, c + 1).Value = headers[c];
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                sheet.Cell(r + 2, c + 1).Value = rows[r][c] ?? "";
        workbook.SaveAs(path);
        return path;
    }

    private string Csv(string name, string content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    private string CsvBytes(string name, byte[] content)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    private static byte[] Ansi(string content) =>
        System.Text.Encoding.Latin1.GetBytes(content);

    [Fact]
    public void ReadCsv_Utf8NoBom_ImportsAccentedText()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes("Task,Hours\nCafé review,1\n");

        var preview = SpreadsheetReader.Read(CsvBytes("utf8.csv", bytes));

        Assert.Equal(["Task", "Hours"], preview.Headers);
        Assert.Equal("Café review", preview.Rows[0].Cells[0]);
    }

    [Fact]
    public void ReadCsv_Utf8WithBom_StripsBomAndImports()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(System.Text.Encoding.UTF8.GetBytes("Task,Hours\nSetup,1.5\n"))
            .ToArray();

        var preview = SpreadsheetReader.Read(CsvBytes("bom.csv", bytes));

        Assert.Equal(["Task", "Hours"], preview.Headers);
        Assert.Equal("Setup", preview.Rows[0].Cells[0]);
        Assert.Equal(1.5m, decimal.Parse(preview.Rows[0].Cells[1]!, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ReadCsv_AnsiWindows1252_ImportsAccentsAndPunctuation()
    {
        // Excel ANSI CSV: é = 0xE9 (Latin-1), en dash = 0x96 (CP1252-only).
        var bytes = Ansi("Task,Hours\n")
            .Concat(new byte[] { (byte)'C', (byte)'a', (byte)'f', 0xE9, (byte)',', (byte)'1', (byte)'\n' })
            .Concat(new byte[] { (byte)'D', (byte)'o', 0x96, (byte)'D', (byte)'o', (byte)',', (byte)'2', (byte)'\n' })
            .ToArray();

        var preview = SpreadsheetReader.Read(CsvBytes("ansi.csv", bytes));

        Assert.Equal("Café", preview.Rows[0].Cells[0]);
        Assert.Equal("Do–Do", preview.Rows[1].Cells[0]);
    }

    [Fact]
    public void ReadCsv_EscapedQuoteInQuotedField_ReadsField()
    {
        var path = Csv("esc.csv", "Task,Note\n\"Say \"\"hi\"\"\",1\n");

        var preview = SpreadsheetReader.Read(path);

        Assert.Equal("Say \"hi\"", preview.Rows[0].Cells[0]);
    }

    [Fact]
    public void Suggest_TaskHoursRate_MapsCorrectly()
    {
        var mapping = ColumnMapping.Suggest(["Task", "Hours", "Rate"]);
        Assert.Equal(0, mapping.Description);
        Assert.Equal(1, mapping.Quantity);
        Assert.Equal(2, mapping.UnitPrice);
    }

    [Fact]
    public void ReadCsv_EmptyFile_NoHeadersInsteadOfCrash()
    {
        var path = Csv("empty.csv", "");

        var preview = SpreadsheetReader.Read(path);

        Assert.Empty(preview.Headers);
        Assert.Empty(preview.Rows);
    }

    [Fact]
    public void ReadXlsx_RetrievesHeadersAndRows()
    {
        var path = Xlsx("a.xlsx", ["Task", "Hours", "Rate"],
            ["Setup", "1.5", "85"],
            ["Build", "2", "85"]);

        var preview = SpreadsheetReader.Read(path);

        Assert.Equal(["Task", "Hours", "Rate"], preview.Headers);
        Assert.Equal(2, preview.Rows.Count);
        Assert.Equal("Setup", preview.Rows[0].Cells[0]);
        Assert.Equal("85", preview.Rows[0].Cells[2]);
    }

    [Fact]
    public void Import_XlsxValidRows_ProducesLines()
    {
        var preview = SpreadsheetReader.Read(Xlsx("b.xlsx", ["Task", "Hours", "Rate"],
            ["Setup", "1.5", "85"]));

        var (lines, errors) = InvoiceImporter.Import(preview, ColumnMapping.Suggest(preview.Headers));

        Assert.Empty(errors);
        var line = Assert.Single(lines);
        Assert.Equal("Setup", line.Description);
        Assert.Equal(1.5m, line.Quantity);
        Assert.Equal(85m, line.UnitPrice);
    }

    [Fact]
    public void Import_CsvValidRows_ProducesLines()
    {
        var path = Csv("c.csv", "Task,Hours,Rate\n\"Fix bug, again\",2,90\nReview,1,90\n");

        var preview = SpreadsheetReader.Read(path);
        var (lines, errors) = InvoiceImporter.Import(preview, ColumnMapping.Suggest(preview.Headers));

        Assert.True(errors.Count == 0, string.Join("; ", errors));
        Assert.Equal(2, lines.Count);
        Assert.Equal("Fix bug, again", lines[0].Description);
        Assert.Equal(2m, lines[0].Quantity);
    }

    [Fact]
    public void Import_PartiallyInvalid_ReportsRowAndImportsRest()
    {
        // Row 4 (data row 3) has a non-numeric quantity.
        var preview = SpreadsheetReader.Read(Xlsx("d.xlsx", ["Task", "Hours", "Rate"],
            ["A", "1", "85"],
            ["B", "2", "85"],
            ["C", "abc", "85"]));

        var (lines, errors) = InvoiceImporter.Import(preview, ColumnMapping.Suggest(preview.Headers));

        Assert.Equal(2, lines.Count);
        var error = Assert.Single(errors);
        Assert.Contains("Row 4", error);
        Assert.Contains("quantity", error);
    }

    [Fact]
    public void Import_EmptyDescription_Rejected()
    {
        var preview = SpreadsheetReader.Read(Xlsx("e.xlsx", ["Task", "Hours"],
            ["", "1"],
            ["Good", "2"]));

        var (lines, errors) = InvoiceImporter.Import(preview, ColumnMapping.Suggest(preview.Headers));

        Assert.Single(lines);
        Assert.Contains("description", Assert.Single(errors));
    }

    [Fact]
    public void Import_UnmappedDescription_Refused()
    {
        var preview = SpreadsheetReader.Read(Xlsx("f.xlsx", ["A", "B"], ["x", "y"]));

        var (lines, errors) = InvoiceImporter.Import(preview, new ColumnMapping());

        Assert.Empty(lines);
        Assert.Contains("description", Assert.Single(errors));
    }

    [Fact]
    public void Import_UnmappedColumns_DefaultQuantityOnePriceZero()
    {
        var preview = SpreadsheetReader.Read(Xlsx("g.xlsx", ["Task"], ["Do things"]));

        var (lines, errors) = InvoiceImporter.Import(preview, new ColumnMapping(Description: 0));

        Assert.Empty(errors);
        var line = Assert.Single(lines);
        Assert.Equal(1m, line.Quantity);
        Assert.Equal(0m, line.UnitPrice);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }
}
