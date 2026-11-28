using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using InvoicingApp.Core.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace InvoicingApp;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow
            {
                DataContext = AppServices.Services.GetRequiredService<MainWindowViewModel>(),
            };
        base.OnFrameworkInitializationCompleted();
    }
}
