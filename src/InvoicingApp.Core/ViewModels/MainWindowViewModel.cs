using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace InvoicingApp.Core.ViewModels;

public sealed record NavItem(string Title, object Page);

public partial class MainWindowViewModel(
    InvoiceListViewModel invoices,
    ReportsViewModel reports,
    CustomerListViewModel customers,
    SettingsViewModel settings) : ObservableObject
{
    public IReadOnlyList<NavItem> NavItems { get; } =
    [
        new NavItem("Invoices", invoices),
        new NavItem("Reports", reports),
        new NavItem("Customers", customers),
        new NavItem("Settings", settings),
    ];

    [ObservableProperty]
    private NavItem? selectedNavItem;
}
