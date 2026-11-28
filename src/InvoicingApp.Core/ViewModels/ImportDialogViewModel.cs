using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class ImportDialogViewModel : ObservableObject
{
    private readonly ImportPreview? _preview;

    public string FileName { get; }

    public IReadOnlyList<string> Headers => _preview?.Headers ?? [];

    [ObservableProperty] public partial int DescriptionIndex { get; set; } = -1;
    [ObservableProperty] public partial int QuantityIndex { get; set; } = -1;
    [ObservableProperty] public partial int UnitPriceIndex { get; set; } = -1;
    [ObservableProperty] public partial IReadOnlyList<string> ValidationReport { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<InvoiceLine>? ImportedLines { get; set; }

    public bool HasResult => ImportedLines is not null;

    public ImportDialogViewModel(string path)
    {
        FileName = Path.GetFileName(path);
        try
        {
            _preview = SpreadsheetReader.Read(path);
        }
        catch (System.Exception ex)
        {
            ValidationReport = [$"Could not read {FileName}: {ex.Message}"];
            return;
        }

        var suggested = ColumnMapping.Suggest(_preview.Headers);
        DescriptionIndex = suggested.Description;
        QuantityIndex = suggested.Quantity;
        UnitPriceIndex = suggested.UnitPrice;
    }

    [RelayCommand]
    private void Validate()
    {
        if (_preview is null) return;
        var (lines, errors) = InvoiceImporter.Import(_preview,
            new ColumnMapping(DescriptionIndex, QuantityIndex, UnitPriceIndex));
        ImportedLines = lines;
        ValidationReport = errors.Count > 0 ? errors : [$"All {lines.Count} rows are valid."];
        OnPropertyChanged(nameof(CanImport));
        OnPropertyChanged(nameof(ImportCount));
    }

    /// <summary>True when validation produced at least one importable line.</summary>
    public bool CanImport => HasResult && ImportedLines!.Count > 0;
    public int ImportCount => ImportedLines?.Count ?? 0;
}
