using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using Xunit;

namespace InvoicingApp.Tests;

public class ClipboardPasteTests
{
    [Fact]
    public void Paste_RowsWithoutAmount_ImportWithZeroPrice()
    {
        var preview = ClipboardParser.Read("Oct 30 2026\t4084\tSwiss Connection\r\nOct 27 2026\t4083\tMaster Clockmakers\n");
        var (lines, errors) = PasteImporter.Import(preview, PasteMapping.Positional(preview.Headers.Count));

        Assert.Empty(errors);
        Assert.Equal(2, lines.Count);
        Assert.Equal(new DateOnly(2026, 10, 30), lines[0].Date);
        Assert.Equal("4084", lines[0].Ref);
        Assert.Equal("Swiss Connection", lines[0].Description);
        Assert.Equal(1m, lines[0].Quantity);
        Assert.Equal(0m, lines[0].UnitPrice);
        Assert.Equal("Master Clockmakers", lines[1].Description);
    }

    [Fact]
    public void Paste_RowWithAmount_ImportsAsUnitPrice()
    {
        var preview = ClipboardParser.Read("Oct 27 2026\t4083\tMaster Clockmakers\t12.00");
        var (lines, errors) = PasteImporter.Import(preview, PasteMapping.Positional(preview.Headers.Count));

        Assert.Empty(errors);
        Assert.Equal(12.00m, lines[0].UnitPrice);
    }

    [Fact]
    public void Paste_AmountWithCurrencySymbol_Parses()
    {
        var preview = ClipboardParser.Read("Oct 27 2026\t4083\tMaster Clockmakers\t$166.06");
        var (lines, errors) = PasteImporter.Import(preview, PasteMapping.Positional(preview.Headers.Count));

        Assert.Empty(errors);
        Assert.Equal(166.06m, lines[0].UnitPrice);
    }

    [Fact]
    public void Paste_QuotedCellKeepsTabsAndNewlines()
    {
        var preview = ClipboardParser.Read("Oct 30 2026\t4084\t\"Swiss\r\nConnection\tAG\"");
        var (lines, _) = PasteImporter.Import(preview, PasteMapping.Positional(preview.Headers.Count));

        Assert.Equal("Swiss\r\nConnection\tAG", lines[0].Description);
    }

    [Fact]
    public void Paste_TrailingSpaces_AreTrimmed()
    {
        var preview = ClipboardParser.Read(" Oct 30 2026 \t 4084 \t Swiss Connection \t 166.06 ");
        var (lines, _) = PasteImporter.Import(preview, PasteMapping.Positional(preview.Headers.Count));

        Assert.Equal("4084", lines[0].Ref);
        Assert.Equal("Swiss Connection", lines[0].Description);
        Assert.Equal(166.06m, lines[0].UnitPrice);
    }

    [Fact]
    public void Paste_EmptyDescriptions_AreSkippedAndReported()
    {
        var text = string.Join("\r\n",
            "Oct 30 2026\t4084\tSwiss Connection",
            "Oct 31 2026\t4085\t",
            "Oct 27 2026\t4083\tMaster Clockmakers",
            "Oct 28 2026\t4086\t",
            "Oct 29 2026\t4087\tEndpoint work");
        var preview = ClipboardParser.Read(text);
        var (lines, errors) = PasteImporter.Import(preview, PasteMapping.Positional(preview.Headers.Count));

        Assert.Equal(3, lines.Count);
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void Paste_UnparseableDate_FallsBackIntoDescription()
    {
        var preview = ClipboardParser.Read("Q3 batch\t4084\tSwiss Connection");
        var (lines, errors) = PasteImporter.Import(preview, PasteMapping.Positional(preview.Headers.Count));

        Assert.Empty(errors);
        Assert.Null(lines[0].Date);
        Assert.Equal("", lines[0].Ref);
        Assert.Equal("Q3 batch – 4084 Swiss Connection", lines[0].Description);
        Assert.Equal("Q3 batch – 4084 Swiss Connection", lines[0].DisplayText);
    }

    [Fact]
    public void Paste_DateExplicitlyUnmapped_NoRawTextPrepended()
    {
        var preview = ClipboardParser.Read("Q3 batch\t4084\tSwiss Connection");
        var (lines, _) = PasteImporter.Import(preview, new PasteMapping(Date: -1, Reference: 1, Description: 2));

        Assert.Null(lines[0].Date);
        Assert.Equal("4084", lines[0].Ref);
        Assert.Equal("Swiss Connection", lines[0].Description);
    }

    [Fact]
    public void FitsPositional_ThreeColumnsWithoutAmount_Fits()
        => Assert.True(ClipboardParser.FitsPositional(
            ClipboardParser.Read("Oct 30 2026\t4084\tSwiss Connection")));

    [Fact]
    public void FitsPositional_FourColumnsWithDateAndAmount_Fits()
        => Assert.True(ClipboardParser.FitsPositional(
            ClipboardParser.Read("Oct 27 2026\t4083\tMaster Clockmakers\t166.06")));

    [Fact]
    public void FitsPositional_MoreThanFourColumns_NeedsPicker()
        => Assert.False(ClipboardParser.FitsPositional(
            ClipboardParser.Read("Oct 27 2026\t4083\tACME\tMaster Clockmakers\t166.06\tcall Bob")));

    [Fact]
    public void FitsPositional_ShiftedColumns_NeedsPicker()
        => Assert.False(ClipboardParser.FitsPositional(
            ClipboardParser.Read("Ref 12\tOct 30 2026\tSwiss Connection\t166.06")));

    [Fact]
    public void FitsPositional_NonNumericAmount_NeedsPicker()
        => Assert.False(ClipboardParser.FitsPositional(
            ClipboardParser.Read("Oct 30 2026\t4084\tSwiss Connection\tN/A")));

    [Fact]
    public void Paste_ShiftedColumns_WithMapping_Imports()
    {
        var preview = ClipboardParser.Read("Ref 12\tOct 30 2026\tSwiss Connection\t166.06");
        var (lines, errors) = PasteImporter.Import(preview,
            new PasteMapping(Date: 1, Reference: 0, Description: 2, Amount: 3));

        Assert.Empty(errors);
        Assert.Equal(new DateOnly(2026, 10, 30), lines[0].Date);
        Assert.Equal("Ref 12", lines[0].Ref);
        Assert.Equal("Swiss Connection", lines[0].Description);
        Assert.Equal(166.06m, lines[0].UnitPrice);
    }

    [Fact]
    public void Picker_InitialGuess_PositionalWithLastNumericAmount()
    {
        var preview = ClipboardParser.Read("Oct 27 2026\t4083\tACME\tMaster Clockmakers\t166.06\tcall Bob");
        var picker = new PasteMappingViewModel(preview);

        Assert.Equal(new PasteMapping(0, 1, 3, 4), picker.Mapping);
        Assert.Contains("Master Clockmakers", picker.PreviewText);
        Assert.Contains("166.06", picker.PreviewText);
    }

    [Fact]
    public void Picker_PreviewUpdates_WhenMappingChanges()
    {
        var preview = ClipboardParser.Read("Ref 12\tOct 30 2026\tSwiss Connection\t166.06\textra");
        var picker = new PasteMappingViewModel(preview);
        var before = picker.PreviewText;

        picker.DateIndex = 1;
        picker.ReferenceIndex = 0;
        picker.DescriptionIndex = 2;
        picker.AmountIndex = 3;

        Assert.NotEqual(before, picker.PreviewText);
        Assert.Contains("Oct-30 – Ref 12 Swiss Connection", picker.PreviewText);
        Assert.Contains("166.06", picker.PreviewText);
    }

    [Fact]
    public void Picker_ExampleRow_ShownVerbatim()
    {
        var preview = ClipboardParser.Read("Ref 12\tOct 30 2026\tSwiss Connection\t166.06\textra");
        var picker = new PasteMappingViewModel(preview);

        Assert.Equal(["Ref 12", "Oct 30 2026", "Swiss Connection", "166.06", "extra"], picker.ExampleCells);
    }
}
