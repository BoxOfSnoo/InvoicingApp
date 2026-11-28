using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using InvoicingApp.Core;

namespace InvoicingApp.Core.ViewModels;

/// <summary>One editable filter on the Reports page. Value feeds either a
/// ComboBox (when the descriptor has options) or a TextBox; null/blank = no filter.</summary>
public partial class ReportFilterItem(ReportFilterDescriptor descriptor) : ObservableObject
{
    public ReportFilterDescriptor Descriptor { get; } = descriptor;
    public IReadOnlyList<string> Options => Descriptor.Options;
    public bool HasOptions => Descriptor.Options.Count > 0;
    [ObservableProperty] private string? _value;
}

public partial class ReportsViewModel : ObservableObject
{
    public IReadOnlyList<IReport> Reports { get; }

    public ReportsViewModel(IEnumerable<IReport> reports)
    {
        Reports = [.. reports];
        SelectedReport = Reports.FirstOrDefault();
    }

    [ObservableProperty] private IReport? selectedReport;
    [ObservableProperty] private IReadOnlyList<ReportFilterItem> filterItems = [];
    [ObservableProperty] private IReadOnlyList<ReportColumn> previewColumns = [];
    [ObservableProperty] private IReadOnlyList<IReadOnlyList<string>> previewRows = [];

    /// <summary>Last run; the view uses it for exports so files always match the preview.</summary>
    public ReportResult? LastResult { get; private set; }
    /// <summary>The report that produced LastResult (PDF layout lives on the report class).</summary>
    public IReport? LastReport { get; private set; }

    partial void OnSelectedReportChanged(IReport? value)
    {
        FilterItems = value?.Filters.Select(f => new ReportFilterItem(f)).ToList() ?? [];
        RunReport();
    }

    public string DefaultFileName
    {
        get
        {
            if (SelectedReport is null) return "Report";
            var parts = new List<string> { SelectedReport.Title };
            parts.AddRange(FilterItems.Where(f => !string.IsNullOrWhiteSpace(f.Value)).Select(f => f.Value!));
            return string.Join(" - ", parts);
        }
    }

    /// <summary>Runs the selected report and refreshes the preview.</summary>
    [RelayCommand]
    private void RunReport()
    {
        if (SelectedReport is null) return;
        var values = FilterItems
            .Where(f => !string.IsNullOrWhiteSpace(f.Value))
            .ToDictionary(f => f.Descriptor.Key, f => f.Value);
        var result = SelectedReport.Run(values);
        LastResult = result;
        LastReport = SelectedReport;
        PreviewColumns = result.Columns;
        PreviewRows = result.Rows.Select(row =>
            (IReadOnlyList<string>)row.Select((cell, c) =>
                cell is decimal money && result.Columns[c].IsMoney
                    ? money.ToString("N2")
                    : cell?.ToString() ?? "").ToList()).ToList();
    }

    [ObservableProperty] private string _statusText = "";
    public void SetStatus(string message) => StatusText = message;
}
