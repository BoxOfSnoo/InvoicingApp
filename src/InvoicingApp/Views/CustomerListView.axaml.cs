using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;

namespace InvoicingApp.Views;

public partial class CustomerListView : UserControl
{
    public CustomerListView() => InitializeComponent();

    private async void OnNewCustomerBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not CustomerListViewModel vm) return;
        if (vm.IsDirty)
        {
            var result = await PromptUnsavedAsync("Customer has unsaved edits.");
            if (result == ConfirmResult.Cancelled) return;
            if (result == ConfirmResult.Confirmed && !vm.TrySave()) return;
        }
        vm.NewCommand.Execute(null);
    }

    // --- Unsaved-edits guards. The view owns the prompt because it must run
    // BEFORE the VM selection changes; two-way binding would move first. ---
    private bool _suppressGuard;

    private async void OnCustomerListSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox list || DataContext is not CustomerListViewModel vm) return;
        if (_suppressGuard) return;
        var pending = (Customer?)list.SelectedItem;
        if (!vm.IsDirty || ReferenceEquals(pending, vm.SelectedCustomer))
        {
            vm.SelectedCustomer = pending;
            return;
        }
        // Revert the visual pick while we ask; OneWay binding re-applies it on save/discard.
        SetListSelection(list, vm.SelectedCustomer);
        var result = await PromptUnsavedAsync("Customer has unsaved edits.");
        if (result == ConfirmResult.Cancelled) return;
        if (result == ConfirmResult.Confirmed && !vm.TrySave()) return;
        _suppressGuard = true;
        vm.SelectedCustomer = pending;
        _suppressGuard = false;
    }

    private void SetListSelection(ListBox list, Customer? current)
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

    private async void OnDeleteCustomer(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CustomerListViewModel vm) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var dialog = new ConfirmDialog { DataContext = new ConfirmDialogViewModel("Delete this customer? This cannot be undone.", ConfirmKind.Confirm) };
        if (await dialog.ShowDialog<ConfirmResult>(owner) != ConfirmResult.Confirmed) return;
        vm.DeleteCommand.Execute(null);
    }
}
