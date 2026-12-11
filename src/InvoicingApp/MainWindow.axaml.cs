using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace InvoicingApp;

public partial class MainWindow : Window
{
    private bool _suppressGuard;
    private bool _closeConfirmed;

    public MainWindow()
    {
        InitializeComponent();
        if (Design.IsDesignMode) return;
        var vm = (MainWindowViewModel?)DataContext;
        if (vm is not null) vm.SelectedNavItem = vm.NavItems[0];
    }

    // --- Unsaved-edits guards. The view owns the prompt because it must run
    // BEFORE the VM selection changes; two-way binding would move first. ---

    private async void OnNavSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox list || DataContext is not MainWindowViewModel vm) return;
        if (_suppressGuard) return;
        var pending = (NavItem?)list.SelectedItem;
        if (ReferenceEquals(pending, vm.SelectedNavItem))
        {
            vm.SelectedNavItem = pending;
            return;
        }
        if (!await GuardDirtyEditorsAsync(vm))
        {
            // Cancelled: revert the visual pick and stay on the current module.
            SetListSelection(list, vm.SelectedNavItem);
            return;
        }
        _suppressGuard = true;
        vm.SelectedNavItem = pending;
        _suppressGuard = false;
    }

    /// <summary>Prompts for each dirty editor. True = safe to leave (saved or discarded);
    /// false = user cancelled or a save failed.</summary>
    private async System.Threading.Tasks.Task<bool> GuardDirtyEditorsAsync(MainWindowViewModel vm)
    {
        if (vm.Invoices.IsDirty && !await GuardEditorAsync("Invoice has unsaved edits.", vm.Invoices.TrySave))
            return false;
        if (vm.Customers.IsDirty && !await GuardEditorAsync("Customer has unsaved edits.", vm.Customers.TrySave))
            return false;
        return true;
    }

    private async System.Threading.Tasks.Task<bool> GuardEditorAsync(string message, Func<bool> save)
    {
        var dialog = new Views.ConfirmDialog { DataContext = new ConfirmDialogViewModel(message, ConfirmKind.SaveDiscardCancel) };
        var result = await dialog.ShowDialog<ConfirmResult>(this);
        return result switch
        {
            ConfirmResult.Discarded => true,
            ConfirmResult.Confirmed => save(), // a failed save keeps the user on the editor
            _ => false,
        };
    }

    private void SetListSelection(ListBox list, NavItem? current)
    {
        _suppressGuard = true;
        list.SelectedItem = current;
        _suppressGuard = false;
    }

    private async System.Threading.Tasks.Task PromptThenCloseAsync(MainWindowViewModel vm)
    {
        if (!await GuardDirtyEditorsAsync(vm)) return; // user cancelled: stay open
        _closeConfirmed = true;
        Close();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // Restore the remembered placement when it is still visible on a current monitor;
        // otherwise (first run, changed monitor layout, corrupt state) use the safe default.
        var bounds = AppServices.Services.GetRequiredService<WindowStateConfig>().Load();
        if (bounds is not null &&
            WindowPlacement.IsOnScreen(bounds.X, bounds.Y, bounds.Width, bounds.Height, WorkingAreasDip()))
        {
            var scale = DesktopScaling;
            Position = new PixelPoint((int)Math.Round(bounds.X * scale), (int)Math.Round(bounds.Y * scale));
            Width = bounds.Width;
            Height = bounds.Height;
            if (bounds.Maximized) WindowState = WindowState.Maximized;
            return;
        }

        DefaultPlacement();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (Design.IsDesignMode) return;

        // e.Cancel must be set synchronously — the async prompt cannot stop a close
        // already in flight, so cancel now and re-close once the user answers.
        if (DataContext is MainWindowViewModel vm && !_closeConfirmed && (vm.Invoices.IsDirty || vm.Customers.IsDirty))
        {
            e.Cancel = true;
            _ = PromptThenCloseAsync(vm);
            return;
        }
        _closeConfirmed = true;

        // A maximized window reports full-screen bounds; keep the stored normal bounds
        // so un-maximizing later returns to the remembered size.
        var config = AppServices.Services.GetRequiredService<WindowStateConfig>();
        if (WindowState == WindowState.Maximized)
        {
            var saved = config.Load();
            var scale = DesktopScaling;
            config.Save(new WindowStateConfig.WindowBounds(
                saved?.X ?? Position.X / scale, saved?.Y ?? Position.Y / scale,
                saved?.Width ?? Width, saved?.Height ?? Height, Maximized: true));
        }
        else
        {
            var scale = DesktopScaling;
            config.Save(new WindowStateConfig.WindowBounds(
                Position.X / scale, Position.Y / scale, Width, Height, Maximized: false));
        }
    }

    private void DefaultPlacement()
    {
        // Size to 80% of the primary screen.
        var screen = Screens.Primary;
        if (screen is null) return;
        var scale = DesktopScaling;
        Width = screen.WorkingArea.Width / scale * 0.8;
        Height = screen.WorkingArea.Height / scale * 0.8;
    }

    private (double Left, double Top, double Width, double Height)[] WorkingAreasDip() =>
        Screens.All.Select(s => (
            s.WorkingArea.X / s.Scaling, s.WorkingArea.Y / s.Scaling,
            s.WorkingArea.Width / s.Scaling, s.WorkingArea.Height / s.Scaling)).ToArray();
}
