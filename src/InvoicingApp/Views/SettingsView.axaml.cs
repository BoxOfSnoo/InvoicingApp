using System;
using System.ComponentModel;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Data;
using InvoicingApp.Reports;
using Microsoft.Extensions.DependencyInjection;

namespace InvoicingApp.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        BusinessProfile.DataContext = AppServices.Services.GetRequiredService<BusinessProfileViewModel>();
        TaxesTab.DataContext = AppServices.Services.GetRequiredService<TaxesViewModel>();
        if (DataContext is SettingsViewModel vm)
        {
            Subscribe(vm);
            RenderPreview(vm.SelectedTheme);
            App.ApplyAppTheme(vm.AppTheme);
        }

        DataContextChanged += (s, e) =>
        {
            if (DataContext is SettingsViewModel current)
            {
                Subscribe(current);
                RenderPreview(current.SelectedTheme);
                App.ApplyAppTheme(current.AppTheme);
            }
        };

        // The view model is a singleton; detach on unload so old views do not linger on it.
        Unloaded += (s, e) =>
        {
            if (_subscribed is not null)
            {
                _subscribed.PropertyChanged -= OnViewModelPropertyChanged;
                _subscribed = null;
            }
        };
    }

    private SettingsViewModel? _subscribed;

    private void Subscribe(SettingsViewModel vm)
    {
        if (_subscribed == vm) return;
        if (_subscribed is not null)
            _subscribed.PropertyChanged -= OnViewModelPropertyChanged;
        _subscribed = vm;
        vm.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not SettingsViewModel vm) return;
        if (e.PropertyName == nameof(SettingsViewModel.SelectedTheme))
            RenderPreview(vm.SelectedTheme);
        else if (e.PropertyName == nameof(SettingsViewModel.AppTheme))
            App.ApplyAppTheme(vm.AppTheme);
    }

    /// <summary>Renders the selected theme's sample invoice to PNG and shows it.</summary>
    private void RenderPreview(string theme)
    {
        try
        {
            var png = InvoiceReport.RenderThemePng(theme);
            using var stream = new MemoryStream(png);
            (ThemePreview.Source as Bitmap)?.Dispose();
            ThemePreview.Source = new Bitmap(stream);
        }
        catch (Exception ex)
        {
            if (DataContext is SettingsViewModel vm)
                vm.SetStatus($"Preview failed: {ex.Message}");
        }
    }

    private async void OnBackupDatabase(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Backup database",
            SuggestedFileName = $"invoices-backup-{DateTime.Now:yyyy-MM-dd}.db",
            FileTypeChoices = [new FilePickerFileType("SQLite database") { Patterns = ["*.db"] }],
        });
        if (file is null) return;
        var path = file.TryGetLocalPath();
        if (path is null) return;

        try
        {
            SqliteDatabase.BackupTo(vm.DatabasePath, path);
        }
        catch (Exception ex)
        {
            vm.SetStatus($"Backup failed: {ex.Message}");
            return;
        }
        vm.SetStatus($"Backup written to {Path.GetFileName(path)}.");
    }

    private async void OnOpenDatabase(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open database",
            FileTypeFilter = [new FilePickerFileType("SQLite database") { Patterns = ["*.db", "*.sqlite"] }],
            AllowMultiple = false,
        });
        var path = files.Count == 1 ? files[0].TryGetLocalPath() : null;
        if (path is null) return;

        SwitchToDatabase(vm, owner, path);
    }

    /// <summary>Double-click on the recent databases list switches to the selected entry.</summary>
    private void OnRecentDatabaseDoubleTapped(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        if (sender is not ListBox { SelectedItem: string path }) return;
        if (DataContext is not SettingsViewModel vm) return;
        if (path == vm.DatabasePath) return; // already active: no-op
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        SwitchToDatabase(vm, owner, path);
    }

    /// <summary>Validates a database file, then makes it active and rebuilds the app around it.</summary>
    private void SwitchToDatabase(SettingsViewModel vm, Window owner, string path)
    {
        // Validate before committing: a file that cannot be opened must not become the pointer.
        // shortcut: SQLite-specific validation lives in the view layer; Core stays provider-free
        try
        {
            new SqliteDatabase(path);
        }
        catch (Exception ex)
        {
            vm.SetStatus($"Could not open database: {ex.Message}");
            return;
        }

        vm.SwitchDatabase(path);
        HotReload(owner);
    }

    private async void OnNewDatabase(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm) return;
        if (TopLevel.GetTopLevel(this) is not Window owner) return;

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "New database",
            SuggestedFileName = "invoices.db",
            FileTypeChoices = [new FilePickerFileType("SQLite database") { Patterns = ["*.db"] }],
        });
        if (file is null) return;
        var path = file.TryGetLocalPath();
        if (path is null) return;

        // Creating a fresh file only; an existing DB must be picked via Open Database instead.
        if (File.Exists(path))
        {
            vm.SetStatus($"{Path.GetFileName(path)} already exists. Use Open Database... to switch to it.");
            return;
        }

        // shortcut: SQLite-specific validation lives in the view layer; Core stays provider-free
        try
        {
            new SqliteDatabase(path);
        }
        catch (Exception ex)
        {
            vm.SetStatus($"Could not create database: {ex.Message}");
            return;
        }

        vm.SwitchDatabase(path);
        HotReload(owner);
    }

    /// <summary>
    /// Applies the new database without restarting: rebuilds every service/view model from the
    /// saved pointer and rebinds the window. Views are recreated by the ViewLocator for the new
    /// view models, so stale page instances bound to the old database are simply replaced.
    /// </summary>
    private static void HotReload(Avalonia.Controls.Window owner)
    {
        AppServices.Configure();
        var viewModel = AppServices.Services.GetRequiredService<MainWindowViewModel>();
        // The main window constructor normally picks the first page; it does not rerun here.
        viewModel.SelectedNavItem = viewModel.NavItems[0];
        owner.DataContext = viewModel;
    }
}
