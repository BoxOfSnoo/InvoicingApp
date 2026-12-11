using Avalonia.Controls;
using Avalonia.Input;
using InvoicingApp.Core.ViewModels;

namespace InvoicingApp.Views;

public partial class CustomerListView : UserControl
{
    public CustomerListView() => InitializeComponent();

    private void OnNewCustomerBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is CustomerListViewModel vm)
            vm.NewCommand.Execute(null);
    }
}
