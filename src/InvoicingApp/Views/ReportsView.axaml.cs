using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Exports;

namespace InvoicingApp.Views;

public partial class ReportsView : UserControl
{
    private INotifyPropertyChanged? _subscribed;

    public ReportsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => HookViewModel();
        Unloaded += (_, _) => UnhookViewModel();
    }

    private void HookViewModel()
    {
        if (DataContext is not ReportsViewModel vm) return;
        UnhookViewModel();
        _subscribed = vm;
        vm.PropertyChanged += OnViewModelPropertyChanged;
        RebuildColumns();
    }

    private void UnhookViewModel()
    {
        if (_subscribed is not null)
            _subscribed.PropertyChanged -= OnViewModelPropertyChanged;
        _subscribed = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ReportsViewModel.PreviewColumns))
            RebuildColumns();
    }

    private void RebuildColumns()
    {
        if (DataContext is not ReportsViewModel vm) return;
        Preview.Columns.Clear();
        for (int i = 0; i < vm.PreviewColumns.Count; i++)
        {
            var column = vm.PreviewColumns[i];
            var isMoney = column.IsMoney;
            var textColumn = isMoney ? new RightAlignedColumn() : new DataGridTextColumn();
            textColumn.Header = isMoney
                ? new TextBlock { Text = column.Header, TextAlignment = TextAlignment.Right, HorizontalAlignment = HorizontalAlignment.Right }
                : column.Header;
            textColumn.Binding = new Binding($"[{i}]");
            Preview.Columns.Add(textColumn);
        }
    }

    /// <summary>Numeric report columns right-align their cell contents.</summary>
    private sealed class RightAlignedColumn : DataGridTextColumn
    {
        protected override Control GenerateElement(DataGridCell cell, object dataItem)
        {
            var element = (TextBlock)base.GenerateElement(cell, dataItem);
            element.TextAlignment = TextAlignment.Right;
            element.HorizontalAlignment = HorizontalAlignment.Right;
            return element;
        }
    }

    private async void OnExportPdf(object? sender, RoutedEventArgs e) =>
        await ExportAsync("PDF document", "*.pdf", "pdf", (vm, path) => vm.LastReport!.WritePdf(vm.LastResult!, path));

    private async void OnExportExcel(object? sender, RoutedEventArgs e) =>
        await ExportAsync("Excel workbook", "*.xlsx", "xlsx", (vm, path) => ReportFileWriters.WriteExcel(vm.LastResult!, path));

    private async void OnExportCsv(object? sender, RoutedEventArgs e) =>
        await ExportAsync("CSV file", "*.csv", "csv", (vm, path) => ReportFileWriters.WriteCsv(vm.LastResult!, path));

    private async System.Threading.Tasks.Task ExportAsync(
        string typeName, string pattern, string extension,
        Action<ReportsViewModel, string> write)
    {
        if (DataContext is not ReportsViewModel vm || vm.LastResult is null) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = $"Export report — {extension.ToUpper()}",
            SuggestedFileName = vm.DefaultFileName + "." + extension,
            FileTypeChoices = [new FilePickerFileType(typeName) { Patterns = [pattern] }],
        });
        if (file is null) return;
        var path = file.TryGetLocalPath();
        if (path is null) return;

        write(vm, path);
        vm.SetStatus($"Exported {System.IO.Path.GetFileName(path)}");
    }
}
