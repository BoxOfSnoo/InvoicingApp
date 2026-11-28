using System.IO;
using ClosedXML.Excel;
using InvoicingApp.Core.ViewModels;
using Xunit;

namespace InvoicingApp.Tests;

public class ImportDialogViewModelTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("importdialog-").FullName;

    private string SampleSheet(string name)
    {
        var path = Path.Combine(_dir, name);
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet();
        sheet.Cell(1, 1).Value = "Task";
        sheet.Cell(1, 2).Value = "Hours";
        sheet.Cell(1, 3).Value = "Rate";
        sheet.Cell(2, 1).Value = "Setup";
        sheet.Cell(2, 2).Value = "1.5";
        sheet.Cell(2, 3).Value = "85";
        sheet.Cell(3, 1).Value = "Bad row";
        sheet.Cell(3, 2).Value = "oops";
        sheet.Cell(3, 3).Value = "85";
        workbook.SaveAs(path);
        return path;
    }

    [Fact]
    public void Ctor_PrefillsSuggestedMapping()
    {
        var vm = new ImportDialogViewModel(SampleSheet("a.xlsx"));
        Assert.Equal(0, vm.DescriptionIndex);
        Assert.Equal(1, vm.QuantityIndex);
        Assert.Equal(2, vm.UnitPriceIndex);
    }

    [Fact]
    public void Validate_ReportsRejectedRowAndImportsValid()
    {
        var vm = new ImportDialogViewModel(SampleSheet("b.xlsx"));

        vm.ValidateCommand.Execute(null);

        Assert.Single(vm.ImportedLines!);
        Assert.Contains(vm.ValidationReport, r => r.Contains("Row 3") && r.Contains("quantity"));
        Assert.True(vm.CanImport);
        Assert.Equal(1, vm.ImportCount);
    }

    [Fact]
    public void Validate_UnreadableFile_ReportsErrorAndCannotImport()
    {
        var path = Path.Combine(_dir, "not-a-sheet.csv");
        File.WriteAllText(path, "this is not, a real?? header \"unbalanced");
        // shortcut: an .xlsx byte stream that is actually text fails ClosedXML.
        var badPath = Path.Combine(_dir, "bad.xlsx");
        File.WriteAllText(badPath, "not an xlsx");

        var vm = new ImportDialogViewModel(badPath);

        Assert.NotEmpty(vm.ValidationReport);
        Assert.False(vm.CanImport);
        vm.ValidateCommand.Execute(null);
        Assert.False(vm.CanImport);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }
}
