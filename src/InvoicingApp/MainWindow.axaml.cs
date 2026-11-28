using System;
using Avalonia;
using Avalonia.Controls;
using InvoicingApp.Core.ViewModels;

namespace InvoicingApp;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        if (Design.IsDesignMode) return;
        var vm = (MainWindowViewModel?)DataContext;
        if (vm is not null) vm.SelectedNavItem = vm.NavItems[0];
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        // Size to 80% of the primary screen at launch; position/size are not persisted.
        var screen = Screens.Primary;
        if (screen is null) return;
        var scale = DesktopScaling;
        Width = screen.WorkingArea.Width / scale * 0.8;
        Height = screen.WorkingArea.Height / scale * 0.8;
    }
}
