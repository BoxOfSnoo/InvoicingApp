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
