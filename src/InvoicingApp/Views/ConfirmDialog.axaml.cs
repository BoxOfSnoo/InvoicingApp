using Avalonia.Controls;
using Avalonia.Interactivity;
using InvoicingApp.Core.ViewModels;

namespace InvoicingApp.Views;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog() => InitializeComponent();

    private void OnYes(object? sender, RoutedEventArgs e) => Close(ConfirmResult.Confirmed);
    private void OnNo(object? sender, RoutedEventArgs e) => Close(ConfirmResult.Cancelled);
    private void OnSave(object? sender, RoutedEventArgs e) => Close(ConfirmResult.Confirmed);
    private void OnDiscard(object? sender, RoutedEventArgs e) => Close(ConfirmResult.Discarded);
    private void OnCancel(object? sender, RoutedEventArgs e) => Close(ConfirmResult.Cancelled);
}
