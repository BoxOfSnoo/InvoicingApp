using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using InvoicingApp.Core;
using InvoicingApp.Exports;
using Xunit;

namespace InvoicingApp.Tests;

public class ReportFrameworkTests
{
    private static ReportResult Sample() => new(
        "Sample Report",
        [new("Name", false), new("Amount", true)],
        [
            (IReadOnlyList<object>)["a", 1.5m],
            ["b", 2.25m],
            ["Total", 3.75m],
        ],
        HasTotalsRow: true);

    private static string TempPath(string extension) =>
        Path.Combine(Path.GetTempPath(), $"report-{Guid.NewGuid():N}{extension}");

    [Fact]
    public void WriteExcel_WritesTitleHeadersMoneyAndBoldTotals()
    {
        var path = TempPath(".xlsx");
        ReportFileWriters.WriteExcel(Sample(), path);

        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheets.First();
        Assert.Equal("Sample Report", sheet.Cell(1, 1).GetValue<string>());
        Assert.Equal("Name", sheet.Cell(3, 1).GetValue<string>());
        Assert.Equal("Amount", sheet.Cell(3, 2).GetValue<string>());
        Assert.Equal(1.5m, sheet.Cell(4, 2).GetValue<decimal>());
        Assert.Equal(CurrencyText.ExcelCurrencyFormat, sheet.Cell(4, 2).Style.NumberFormat.Format);
        Assert.Equal(3.75m, sheet.Cell(6, 2).GetValue<decimal>());
        Assert.False(sheet.Cell(4, 1).Style.Font.Bold);
        Assert.True(sheet.Cell(6, 1).Style.Font.Bold);
        Assert.True(sheet.Cell(6, 2).Style.Font.Bold);
    }

    [Fact]
    public void WriteCsv_WritesTitleHeadersAndN2Money()
    {
        var path = TempPath(".csv");
        ReportFileWriters.WriteCsv(Sample(), path);

        var lines = File.ReadAllLines(path);
        Assert.Equal("Sample Report", lines[0]);
        Assert.Equal("Name,Amount", lines[1]);
        Assert.Equal("a,1.50", lines[2]);
        Assert.Equal("b,2.25", lines[3]);
        Assert.Equal("Total,3.75", lines[4]);
    }
}
