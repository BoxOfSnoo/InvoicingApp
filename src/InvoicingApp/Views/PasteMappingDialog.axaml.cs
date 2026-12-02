using Avalonia.Controls;
using Avalonia.Interactivity;

namespace InvoicingApp.Views;

public partial class PasteMappingDialog : Window
{
    public PasteMappingDialog() => InitializeComponent();

    private void OnPaste(object? sender, RoutedEventArgs e) => Close(true);
    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
