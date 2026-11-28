using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using InvoicingApp.Core.ViewModels;

namespace InvoicingApp.Views;

public partial class SolidtimePickerDialog : Window
{
    public SolidtimePickerDialog() => InitializeComponent();

    private void OnAddSelected(object? sender, RoutedEventArgs e) =>
        Close((DataContext as SolidtimePickerViewModel)?.BuildSelectedLines() ?? []);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
