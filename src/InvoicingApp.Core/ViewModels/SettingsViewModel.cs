using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsRepository _repository;
    private readonly ISolidtimeConnector _solidtime;
    private readonly DatabaseConfig _config;

    /// <summary>App database file location, shown so the user can back it up.</summary>
    public string DatabasePath { get; }

    [ObservableProperty] public partial string Host { get; set; } = "";
    [ObservableProperty] public partial string Port { get; set; } = "5432";
    [ObservableProperty] public partial string Database { get; set; } = "";
    [ObservableProperty] public partial string User { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial string Script { get; set; } = SolidtimeDefaults.Script;
    [ObservableProperty] public partial string? StatusMessage { get; set; }
    [ObservableProperty] public partial string SelectedTheme { get; set; } = AppSettings.InvoiceThemes[0];
    [ObservableProperty] public partial string NextInvoiceNumberText { get; set; } = "1";

    /// <summary>Theme names shown in the Invoice tab's selection list.</summary>
    public static string[] Themes => AppSettings.InvoiceThemes;

    /// <summary>Records a validated database path as the active one. Applies immediately; remembered for next launch.</summary>
    public void SwitchDatabase(string path)
    {
        _config.Save(path);
        StatusMessage = $"Database set to {Path.GetFileName(path)}.";
    }

    public SettingsViewModel(ISettingsRepository repository, ISolidtimeConnector solidtime, string databasePath,
        DatabaseConfig config)
    {
        _repository = repository;
        _solidtime = solidtime;
        _config = config;
        DatabasePath = databasePath;
        var settings = repository.Get();
        Host = settings.SolidtimeHost;
        Port = settings.SolidtimePort.ToString(CultureInfo.InvariantCulture);
        Database = settings.SolidtimeDatabase;
        User = settings.SolidtimeUser;
        Password = settings.SolidtimePassword;
        if (!string.IsNullOrWhiteSpace(settings.SolidtimeScript))
            Script = settings.SolidtimeScript;
        SelectedTheme = AppSettings.InvoiceThemes.Contains(settings.InvoiceTheme)
            ? settings.InvoiceTheme
            : AppSettings.InvoiceThemes[0];
        NextInvoiceNumberText = settings.NextInvoiceNumber.ToString(CultureInfo.InvariantCulture);
    }

    [RelayCommand]
    private void Save()
    {
        if (!int.TryParse(Port, NumberStyles.None, CultureInfo.InvariantCulture, out var port))
        {
            StatusMessage = "Port must be a number.";
            return;
        }

        _repository.Save(new AppSettings
        {
            SolidtimeHost = Host.Trim(),
            SolidtimePort = port,
            SolidtimeDatabase = Database.Trim(),
            SolidtimeUser = User.Trim(),
            SolidtimePassword = Password,
            SolidtimeScript = Script,
            InvoiceTheme = SelectedTheme,
        });
        StatusMessage = "Settings saved.";
    }

    [RelayCommand]
    private void SetInvoiceNumber()
    {
        if (!int.TryParse(NextInvoiceNumberText, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number < 1)
        {
            StatusMessage = "Next invoice number must be a whole number of 1 or more.";
            return;
        }

        _repository.SetNextInvoiceNumber(number);
        StatusMessage = $"Next invoice will be {number:00000}.";
    }

    [RelayCommand]
    private void TestConnection()
    {
        if (!int.TryParse(Port, NumberStyles.None, CultureInfo.InvariantCulture, out var port))
        {
            StatusMessage = "Port must be a number.";
            return;
        }
        // Tests the saved settings so the tested state is the persisted state.
        SaveCommand.Execute(null);
        var error = _solidtime.TestConnection(new SolidtimeSettings(
            Host.Trim(), port, Database.Trim(), User.Trim(), Password, Script));
        StatusMessage = error is null ? "Connection succeeded." : $"Connection failed: {error}";
    }

    public void SetStatus(string message) => StatusMessage = message;
}
