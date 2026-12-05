using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace InvoicingApp;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Applies the persisted UI theme; shared by startup and the settings switch.</summary>
    public static void ApplyAppTheme(string theme)
    {
        if (Current is null) return;
        Current.RequestedThemeVariant = theme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        ApplyAppTheme(AppServices.Services.GetRequiredService<ISettingsRepository>().Get().AppTheme);
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow
            {
                DataContext = AppServices.Services.GetRequiredService<MainWindowViewModel>(),
            };
        base.OnFrameworkInitializationCompleted();
    }
}
