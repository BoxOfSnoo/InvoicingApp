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
        var config = new DatabaseConfig(System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "InvoicingApp", "config.json"));
        var dbPath = config.Load();
        var db = new SqliteDatabase(dbPath);

        Services = new ServiceCollection()
            .AddSingleton(config)
            .AddSingleton<IBusinessProfileRepository>(new SqliteBusinessProfileRepository(db))
            .AddSingleton<ICustomerRepository>(new SqliteCustomerRepository(db))
            .AddSingleton<IInvoiceRepository>(new SqliteInvoiceRepository(db))
            .AddSingleton<ISettingsRepository>(new SqliteSettingsRepository(db))
            .AddSingleton<ITaxRepository>(new SqliteTaxRepository(db))
            .AddSingleton<ISolidtimeConnector>(new NpgsqlSolidtimeConnector())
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
                sp.GetRequiredService<DatabaseConfig>()))
            .BuildServiceProvider();
    }
}
