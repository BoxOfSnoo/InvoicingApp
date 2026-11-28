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
            vm.PropertyChanged += OnViewModelPropertyChanged;
            RenderPreview(vm.SelectedTheme);
        }
        DataContextChanged += (s, e) =>
        {
            if (DataContext is SettingsViewModel current)
            {
                current.PropertyChanged += OnViewModelPropertyChanged;
                RenderPreview(current.SelectedTheme);
            }
        };
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.SelectedTheme)
            && sender is SettingsViewModel vm)
            RenderPreview(vm.SelectedTheme);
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
            SuggestedFileName = "invoices-backup.db",
            FileTypeChoices = [new FilePickerFileType("SQLite database") { Patterns = ["*.db"] }],
        });
        if (file is null) return;
        var path = file.TryGetLocalPath();
        if (path is null) return;

        File.Copy(vm.DatabasePath, path, overwrite: true);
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
        owner.DataContext = AppServices.Services.GetRequiredService<MainWindowViewModel>();
    }
}
