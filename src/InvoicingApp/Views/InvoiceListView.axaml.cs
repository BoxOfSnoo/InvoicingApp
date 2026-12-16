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

    private async void OnNewInvoiceBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm) return;
        if (vm.IsDirty)
        {
            var result = await PromptUnsavedAsync("Invoice has unsaved edits.");
            if (result == ConfirmResult.Cancelled) return;
            if (result == ConfirmResult.Confirmed && !vm.TrySave()) return;
        }
        vm.NewCommand.Execute(null);
    }

    // --- Unsaved-edits guards. The view owns the prompt because it must run
    // BEFORE the VM selection changes; two-way binding would move first. ---
    private bool _suppressGuard;

    private async void OnInvoiceListSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox list || DataContext is not InvoiceListViewModel vm) return;
        if (_suppressGuard) return;
        var pending = (Invoice?)list.SelectedItem;
        if (!vm.IsDirty || ReferenceEquals(pending, vm.SelectedInvoice))
        {
            vm.SelectedInvoice = pending;
            return;
        }
        // Revert the visual pick while we ask; OneWay binding re-applies it on save/discard.
        SetListSelection(list, vm.SelectedInvoice);
        var result = await PromptUnsavedAsync("Invoice has unsaved edits.");
        if (result == ConfirmResult.Cancelled) return;
        if (result == ConfirmResult.Confirmed && !vm.TrySave()) return;
        _suppressGuard = true;
        vm.SelectedInvoice = pending;
        _suppressGuard = false;
    }

    private void SetListSelection(ListBox list, Invoice? current)
    {
        _suppressGuard = true;
        list.SelectedItem = current;
        _suppressGuard = false;
    }

    private async System.Threading.Tasks.Task<ConfirmResult> PromptUnsavedAsync(string message)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return ConfirmResult.Cancelled;
        var dialog = new ConfirmDialog { DataContext = new ConfirmDialogViewModel(message, ConfirmKind.SaveDiscardCancel) };
        return await dialog.ShowDialog<ConfirmResult>(owner);
    }

    private async System.Threading.Tasks.Task<bool> ConfirmAsync(string message)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return false;
        var dialog = new ConfirmDialog { DataContext = new ConfirmDialogViewModel(message, ConfirmKind.Confirm) };
        return await dialog.ShowDialog<ConfirmResult>(owner) == ConfirmResult.Confirmed;
    }

    private async void OnDeleteInvoice(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm) return;
        if (!await ConfirmAsync("Delete this draft invoice? This cannot be undone.")) return;
        vm.DeleteCommand.Execute(null);
    }

    private async void OnMarkPaid(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm) return;
        if (!await ConfirmAsync("Mark this invoice as paid?")) return;
        vm.MarkPaidCommand.Execute(null);
    }

    private async void OnReopenInvoice(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm || vm.SelectedInvoice is not { Number: { } number }) return;
        if (!await ConfirmAsync($"Reopen this invoice? The number {number} will be retired into this invoice's history.")) return;
        vm.ReopenInvoiceCommand.Execute(null);
    }

    private void SetAddSectionsVisible(bool visible)
    {
        AddHint.IsVisible = !visible;
        AddSections.IsVisible = visible;
    }

    // --- Line reorder drag (pointer-captured on the gripper; the VM owns the level rule). ---
    private InvoiceLine? _dragLine;
    private bool _dragActive;
    private double _dragStartY;
    private int _dropIndex = -1;

    private void OnGripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm || !vm.IsDraft) return;
        if (sender is not Control { DataContext: InvoiceLine line } grip) return;
        if (!e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed) return;
        _dragLine = line;
        _dragActive = false;
        _dragStartY = e.GetPosition(this).Y;
        _dropIndex = -1;
        e.Pointer.Capture(grip);
        e.Handled = true;
    }

    private void OnGripMoved(object? sender, PointerEventArgs e)
    {
        if (_dragLine is null || DataContext is not InvoiceListViewModel vm) return;
        if (!_dragActive)
        {
            // Small threshold so a click on the gripper never counts as a drag.
            if (Math.Abs(e.GetPosition(this).Y - _dragStartY) < 4) return;
            _dragActive = true;
        }
        if (LinesList.ItemsPanelRoot is not { } panel) return;
        // Insertion index: first row whose vertical midpoint the pointer has passed.
        var y = e.GetPosition(panel).Y;
        var index = 0;
        foreach (var child in panel.Children)
        {
            if (y <= child.Bounds.Y + child.Bounds.Height / 2) break;
            index++;
        }
        _dropIndex = index;
        vm.PreviewDrop(_dragLine, index);
    }

    private void OnGripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (DataContext is not InvoiceListViewModel vm) { ResetDrag(); return; }
        if (_dragActive && _dragLine is not null && _dropIndex >= 0)
            vm.MoveLine(_dragLine, _dropIndex);
        vm.CancelDrop();
        ResetDrag();
    }

    private void OnGripCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        // Capture stolen mid-drag: cancel the preview rather than commit a stale index.
        if (_dragLine is not null && _dragActive && DataContext is InvoiceListViewModel vm)
            vm.CancelDrop();
        ResetDrag();
    }

    private void ResetDrag() => (_dragLine, _dragActive, _dropIndex) = (null, false, -1);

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
        // Load before opening the dialog: the query runs off the UI thread (see LoadAsync),
        // so the app stays responsive; the dialog then opens with entries or the error.
        await dialogViewModel.LoadAsync();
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

        var suggested = vm.SuggestedExportFileName(extension);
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

