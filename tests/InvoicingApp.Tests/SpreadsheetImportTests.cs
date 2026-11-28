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
