using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Exports;
using InvoicingApp.Reports;
using Microsoft.Extensions.DependencyInjection;

namespace InvoicingApp.Views;

public partial class InvoiceListView : UserControl
{
    public InvoiceListView() => InitializeComponent();

    private async void OnImportSpreadsheet(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm || !vm.IsDraft) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import spreadsheet",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Spreadsheet") { Patterns = ["*.xlsx", "*.csv"] }],
        });
        if (files.Count == 0) return;
        var path = files[0].TryGetLocalPath();
        if (path is null) return;

        var dialogViewModel = new ImportDialogViewModel(path);
        var dialog = new ImportDialog { DataContext = dialogViewModel };
        if (await dialog.ShowDialog<bool>(owner) && dialogViewModel.ImportedLines is { Count: > 0 } lines)
            vm.AddImportedLines(lines);
    }

    private async void OnPasteLines(object? sender, RoutedEventArgs e) => await PasteFromClipboardAsync();

    private async System.Threading.Tasks.Task PasteFromClipboardAsync()
    {
        if (DataContext is not InvoiceListViewModel vm) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;

        var text = owner.Clipboard is { } clipboard ? await clipboard.TryGetTextAsync() : null;
        // The command owns the draft/empty-clipboard guards and the mapping decision.
        vm.PasteLinesCommand.Execute(text);

        if (vm.PendingPaste is { } preview)
        {
            var dialogViewModel = new PasteMappingViewModel(preview);
            var dialog = new PasteMappingDialog { DataContext = dialogViewModel };
            if (await dialog.ShowDialog<bool>(owner))
                vm.ConfirmPasteMapping(dialogViewModel.Mapping);
            else
                vm.CancelPaste();
        }
    }

    private async void OnInvoiceViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.V) return;
        // Ctrl on Windows/Linux, Cmd (Meta) on macOS; any other modifier disqualifies.
        var pasteModifiers = e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta);
        if (pasteModifiers == 0 || e.KeyModifiers != pasteModifiers) return;
        // Text fields keep their native paste. (Avalonia 12 has no TextBoxBase; TextBox is the base.)
        if (e.Source is TextBox) return;
        await PasteFromClipboardAsync();
        e.Handled = true;
    }

    private void OnAddAreaEntered(object? sender, PointerEventArgs e) => SetAddSectionsVisible(true);

    private void OnAddAreaExited(object? sender, PointerEventArgs e)
    {
        if (!AddSections.IsKeyboardFocusWithin)
            SetAddSectionsVisible(false);
    }

    private void OnAddAreaGotFocus(object? sender, FocusChangedEventArgs e) => SetAddSectionsVisible(true);

    private void OnAddAreaLostFocus(object? sender, FocusChangedEventArgs e)
    {
        if (!ContainsVisual(e.NewFocusedElement as Visual))
            SetAddSectionsVisible(false);
    }

    private void OnAddHintPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is InvoiceListViewModel vm)
            vm.AddLineCommand.Execute(null);
    }

    private void OnNewInvoiceBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is InvoiceListViewModel vm)
            vm.NewCommand.Execute(null);
    }

    private void SetAddSectionsVisible(bool visible)
    {
        AddHint.IsVisible = !visible;
        AddSections.IsVisible = visible;
    }

    private bool ContainsVisual(Visual? element)
    {
        for (var v = element; v is not null; v = v.GetVisualParent())
            if (ReferenceEquals(v, AddArea))
                return true;
        return false;
    }

    private async void OnPullSolidtime(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm || !vm.IsDraft) return;
        if (vm.SelectedCustomer is null)
        {
            vm.SetStatus("Choose a customer first so unrated entries can fall back to the customer rate.");
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner) return;

        // shortcut: view resolves services directly; only the view layer touches the container.
        var services = AppServices.Services;
        var connector = services.GetRequiredService<ISolidtimeConnector>();
        var customer = vm.SelectedCustomer;
        // API-mode rounding is the customer's choice; the DB script already rounds on its own.
        var settings = SolidtimeDefaults.FromAppSettings(services.GetRequiredService<ISettingsRepository>().Get())
            with { RoundingIncrementMinutes = customer.RoundingIncrementMinutes, RoundingDirection = customer.RoundingDirection };

        var dialogViewModel = new SolidtimePickerViewModel(connector, settings, customer.HourlyRate);
        var dialog = new SolidtimePickerDialog { DataContext = dialogViewModel };
        var lines = await dialog.ShowDialog<System.Collections.Generic.IReadOnlyList<InvoiceLine>>(owner);
        if (lines is { Count: > 0 })
            vm.AddImportedLines(lines);
    }

    private async void OnExportPdf(object? sender, RoutedEventArgs e)
    {
        // Theme is a settings-level choice; the document carries only invoice data.
        var theme = AppServices.Services.GetRequiredService<Core.ISettingsRepository>().Get().InvoiceTheme;
        await ExportAsync("PDF", "PDF document", "*.pdf", "pdf", (data, path) => InvoiceReport.Generate(data, path, theme));
    }

    private async void OnExportExcel(object? sender, RoutedEventArgs e) =>
        await ExportAsync("Excel", "Excel workbook", "*.xlsx", "xlsx", InvoiceExcelReport.Generate);

    private async System.Threading.Tasks.Task ExportAsync(
        string title, string typeName, string pattern, string extension,
        Action<InvoiceDocumentData, string> write)
    {
        if (DataContext is not InvoiceListViewModel vm) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var document = vm.BuildDocumentData();
        if (document is null) return;

        var invoice = document.Invoice;
        var suggested = (invoice.Number ?? $"Invoice{invoice.Id:00000}-draft") + "." + extension;
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = $"Export invoice — {title}",
            SuggestedFileName = suggested,
            FileTypeChoices = [new FilePickerFileType(typeName) { Patterns = [pattern] }],
        });
        if (file is null) return;
        var path = file.TryGetLocalPath();
        if (path is null) return;

        write(document, path);
        vm.SetStatus($"Exported {System.IO.Path.GetFileName(path)}");
    }
}

