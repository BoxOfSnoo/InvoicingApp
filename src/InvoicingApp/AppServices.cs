using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using InvoicingApp.Data;
using InvoicingApp.Reports;
using Microsoft.Extensions.DependencyInjection;

namespace InvoicingApp;

internal static class AppServices
{
    public static IServiceProvider Services { get; private set; } = null!;

    public static void Configure()
    {
        var appData = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InvoicingApp");
        var config = new DatabaseConfig(System.IO.Path.Combine(appData, "config.json"));
        var windowState = new WindowStateConfig(System.IO.Path.Combine(appData, "window-state.json"));
        var dbPath = config.Load();
        var db = new SqliteDatabase(dbPath);

        Services = new ServiceCollection()
            .AddSingleton(config)
            .AddSingleton(windowState)
            .AddSingleton(db)
            .AddSingleton<IBusinessProfileRepository>(new SqliteBusinessProfileRepository(db))
            .AddSingleton<ICustomerRepository>(new SqliteCustomerRepository(db))
            .AddSingleton<IInvoiceRepository>(new SqliteInvoiceRepository(db))
            .AddSingleton<ISettingsRepository>(new SecretAwareSettingsRepository(
                new SqliteSettingsRepository(db), SecretStoreFactory.Create(), db))
            .AddSingleton<ITaxRepository>(new SqliteTaxRepository(db))
            .AddSingleton<ISolidtimeConnector>(sp => new SolidtimeConnectorRouter(
                new NpgsqlSolidtimeConnector(),
                new SolidtimeApiConnector(new HttpClientHandler(), PersistRefreshedTokens(sp))))
            .AddSingleton(sp => new SolidtimeOAuthService(new HttpClientHandler()))
            .AddSingleton<IReport>(sp => new InvoiceListingReport(
                sp.GetRequiredService<IInvoiceRepository>(), sp.GetRequiredService<ICustomerRepository>(),
                sp.GetRequiredService<ITaxRepository>()))
            .AddSingleton<IReport>(sp => new TaxesCollectedReport(
                sp.GetRequiredService<IInvoiceRepository>(), sp.GetRequiredService<ICustomerRepository>(),
                sp.GetRequiredService<ITaxRepository>()))
            .AddSingleton<MainWindowViewModel>()
            .AddSingleton<BusinessProfileViewModel>()
            .AddSingleton<CustomerListViewModel>()
            .AddSingleton<InvoiceListViewModel>()
            .AddSingleton<ReportsViewModel>()
            .AddSingleton<TaxesViewModel>()
            .AddSingleton<SettingsViewModel>(sp => new SettingsViewModel(
                sp.GetRequiredService<ISettingsRepository>(), sp.GetRequiredService<ISolidtimeConnector>(), dbPath,
                sp.GetRequiredService<DatabaseConfig>(), sp.GetRequiredService<SolidtimeOAuthService>()))
            .AddSingleton<AboutViewModel>()
            .BuildServiceProvider();
    }

    /// <summary>OAuth refresh rotated the tokens; persist them so the next pull does not re-refresh.</summary>
    private static Action<SolidtimeSettings> PersistRefreshedTokens(IServiceProvider sp) => refreshed =>
    {
        var repository = sp.GetRequiredService<ISettingsRepository>();
        var settings = repository.Get();
        settings.SolidtimeOAuthAccessToken = refreshed.OAuthAccessToken;
        settings.SolidtimeOAuthRefreshToken = refreshed.OAuthRefreshToken;
        settings.SolidtimeOAuthExpiresAt = refreshed.OAuthExpiresAt;
        repository.Save(settings);
    };
}
