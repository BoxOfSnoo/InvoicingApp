using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace InvoicingApp.Core.ViewModels;

/// <summary>Column-mapping state for the paste picker: one combo per field (blank = none),
/// the first pasted row shown as an example, and a live preview of how it parses.
/// Nothing here is persisted between pastes.</summary>
public partial class PasteMappingViewModel : ObservableObject
{
    private readonly ImportPreview _preview;

    public IReadOnlyList<string> Headers => _preview.Headers;
    public IReadOnlyList<string?> ExampleCells => _preview.Rows.Count > 0 ? _preview.Rows[0].Cells : [];

    [ObservableProperty] public partial int DateIndex { get; set; } = -1;
    [ObservableProperty] public partial int ReferenceIndex { get; set; } = -1;
    [ObservableProperty] public partial int DescriptionIndex { get; set; } = -1;
    [ObservableProperty] public partial int AmountIndex { get; set; } = -1;
    [ObservableProperty] public partial string PreviewText { get; set; } = "";

    public PasteMappingViewModel(ImportPreview preview)
    {
        _preview = preview;
        // Initial guess: positional date and reference; amount the last purely numeric
        // column; description the column before it. Columns in between are skipped.
        DateIndex = 0;
        if (preview.Headers.Count > 1) ReferenceIndex = 1;
        AmountIndex = preview.Rows.Count > 0 ? LastNumericColumn(preview.Rows[0]) : -1;
        if (AmountIndex < 0 && preview.Headers.Count > 3) AmountIndex = 3;
        DescriptionIndex = AmountIndex > 2 ? AmountIndex - 1
            : preview.Headers.Count > 2 ? 2 : -1;
        UpdatePreview();
    }

    public PasteMapping Mapping => new(DateIndex, ReferenceIndex, DescriptionIndex, AmountIndex);

    partial void OnDateIndexChanged(int value) => UpdatePreview();
    partial void OnReferenceIndexChanged(int value) => UpdatePreview();
    partial void OnDescriptionIndexChanged(int value) => UpdatePreview();
    partial void OnAmountIndexChanged(int value) => UpdatePreview();

    private static int LastNumericColumn(ImportRow row)
    {
        for (var i = row.Cells.Count - 1; i >= 0; i--)
            if (ClipboardParser.TryAmount(row.Cells[i], out _)) return i;
        return -1;
    }

    private void UpdatePreview()
    {
        if (_preview.Rows.Count == 0)
        {
            PreviewText = "No rows to preview.";
            return;
        }
        var (lines, errors) = PasteImporter.Import(
            new ImportPreview(_preview.Headers, [_preview.Rows[0]]), Mapping);
        PreviewText = lines.Count > 0
            ? $"{lines[0].DisplayText} — qty {lines[0].Quantity:0.##}, price {CurrencyText.Format(lines[0].UnitPrice)}"
            : errors.FirstOrDefault() ?? "No line from this row.";
    }
}
