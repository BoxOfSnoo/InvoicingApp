using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace InvoicingApp.Core.ViewModels;

/// <summary>Nav entry: SVG path data is 16×16, stroke-rendered, and drawn by hand for the sidebar.</summary>
public sealed record NavItem(string Title, object Page, string Icon);

public partial class MainWindowViewModel(
    InvoiceListViewModel invoices,
    ReportsViewModel reports,
    CustomerListViewModel customers,
    SettingsViewModel settings,
    AboutViewModel about) : ObservableObject
{
    public IReadOnlyList<NavItem> NavItems { get; } =
    [
        new NavItem("Invoices", invoices, "M4 1.5h5.5L13 5v9.5H4z M9.5 1.5V5H13 M6.5 8h4 M6.5 11h4"),
        new NavItem("Reports", reports, "M2.5 13.5h11 M4.5 13.5v-3h2v3 M8 13.5v-6h2v6 M11.5 13.5v-4.5h2v4.5"),
        new NavItem("Customers", customers, "M8 7.2a2.6 2.6 0 1 0 0-5.2 2.6 2.6 0 0 0 0 5.2z M2.8 14.5c0-2.9 2.3-4.7 5.2-4.7s5.2 1.8 5.2 4.7"),
        new NavItem("Settings", settings, "M2 4.5h6.5 M11.5 4.5H14 M2 11.5h3 M8 11.5H14 M9.5 2.7a1.8 1.8 0 1 0 0 3.6 1.8 1.8 0 1 0 0-3.6 M6 9.7a1.8 1.8 0 1 0 0 3.6 1.8 1.8 0 1 0 0-3.6"),
        new NavItem("About", about, "M8 14.5a6.5 6.5 0 1 0 0-13 6.5 6.5 0 0 0 0 13z M8 4.5v.1 M8 7v4"),
    ];

    [ObservableProperty] public partial NavItem? SelectedNavItem { get; set; }

    /// <summary>The editors the window's unsaved-edits guards prompt about.</summary>
    public InvoiceListViewModel Invoices => invoices;
    public CustomerListViewModel Customers => customers;

    /// <summary>Window title carrying the open database path, so it is always visible.</summary>
    public string WindowTitle => $"InvoicingApp — {settings.DatabasePath}";

    /// <summary>Version shown by the sidebar's small label; same source as the About page.</summary>
    public string Version => about.Version;

    partial void OnSelectedNavItemChanged(NavItem? value)
    {
        // Each visit re-pulls data possibly edited on another page: reports re-run so
        // invoice changes show up, the invoice editor reloads its customer dropdown.
        if (value?.Page is ReportsViewModel) reports.RunReportCommand.Execute(null);
        else if (value?.Page is InvoiceListViewModel) invoices.RefreshCustomers();
    }
}
