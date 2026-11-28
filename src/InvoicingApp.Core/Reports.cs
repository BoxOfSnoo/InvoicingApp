using System.Collections.Generic;

namespace InvoicingApp.Core;

public sealed record ReportColumn(string Header, bool IsMoney);

/// <summary>Rows are lists of cells: string or decimal (money). A totals row is the
/// last row with HasTotalsRow = true so writers can emphasize it.</summary>
public sealed record ReportResult(
    string Title,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyList<object>> Rows,
    bool HasTotalsRow = false);

/// <summary>A filter with Options renders as a ComboBox, without as a TextBox.
/// An empty selection/blank value means "no filter".</summary>
public sealed record ReportFilterDescriptor(string Key, string Label, IReadOnlyList<string> Options);

/// <summary>One report = one self-contained class: title, filters, row query and PDF layout.</summary>
public interface IReport
{
    string Title { get; }
    IReadOnlyList<ReportFilterDescriptor> Filters { get; }
    ReportResult Run(IReadOnlyDictionary<string, string?> values);
    void WritePdf(ReportResult result, string path);
}
