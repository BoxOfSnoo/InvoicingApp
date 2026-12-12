using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace InvoicingApp.Core.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsRepository _repository;
    private readonly ISolidtimeConnector _solidtime;
    private readonly SolidtimeOAuthService _oauth;
    private readonly DatabaseConfig _config;

    // OAuth tokens are loaded/persisted but never edited as text; sign-in refreshes them.
    private string _oauthAccessToken = "";
    private string _oauthRefreshToken = "";
    private DateTimeOffset _oauthExpiresAt;
    // Suppresses the AppTheme persistence hook while the view model loads from the repository.
    private bool _loading;

    /// <summary>App database file location, shown so the user can back it up.</summary>
    public string DatabasePath { get; }

    /// <summary>Recently used database files, most recent first (max 5).</summary>
    public ObservableCollection<string> RecentDatabases { get; } = [];

    [ObservableProperty] public partial string Host { get; set; } = "";
    [ObservableProperty] public partial string Port { get; set; } = "5432";
    [ObservableProperty] public partial string Database { get; set; } = "";
    [ObservableProperty] public partial string User { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial string Script { get; set; } = SolidtimeDefaults.Script;
    [ObservableProperty] public partial string? StatusMessage { get; set; }
    [ObservableProperty] public partial string SelectedTheme { get; set; } = AppSettings.InvoiceThemes[0];
    [ObservableProperty] public partial string NextInvoiceNumberText { get; set; } = "1";

    // solidtime API mode. Database mode keeps the PostgreSQL fields above.
    [ObservableProperty] public partial bool UseApi { get; set; }
    [ObservableProperty] public partial string ApiEndpoint { get; set; } = "";
    [ObservableProperty] public partial bool UseOAuth { get; set; }
    [ObservableProperty] public partial string ApiToken { get; set; } = "";
    [ObservableProperty] public partial string OAuthClientId { get; set; } = "";
    [ObservableProperty] public partial string OAuthOrganizationId { get; set; } = "";
    [ObservableProperty] public partial bool SignedIn { get; set; }
    public ObservableCollection<SolidtimeOrganization> Organizations { get; } = [];

    public SolidtimeOrganization? SelectedOrganization
    {
        get => _selectedOrganization;
        set
        {
            if (SetProperty(ref _selectedOrganization, value))
                OAuthOrganizationId = value?.Id ?? "";
        }
    }
    private SolidtimeOrganization? _selectedOrganization;

    /// <summary>Theme names shown in the Invoice tab's selection list.</summary>
    public static string[] Themes => AppSettings.InvoiceThemes;

    public static string[] AppThemeOptions => AppSettings.AppThemes;

    /// <summary>Application UI theme: "Light", "Dark" or "System". Applied by the view layer.</summary>
    [ObservableProperty] public partial string AppTheme { get; set; } = "System";

    partial void OnAppThemeChanged(string value)
    {
        if (_loading) return;
        // Persist immediately through a fresh read so only this field changes.
        var settings = _repository.Get();
        settings.AppTheme = value;
        _repository.Save(settings);
    }

    /// <summary>Records a validated database path as the active one. Applies immediately; remembered for next launch.</summary>
    public void SwitchDatabase(string path)
    {
        _config.Save(path);
        RecentDatabases.Remove(path);
        RecentDatabases.Insert(0, path);
        while (RecentDatabases.Count > 5)
            RecentDatabases.RemoveAt(RecentDatabases.Count - 1);
        StatusMessage = $"Database set to {Path.GetFileName(path)}.";
    }

    public SettingsViewModel(ISettingsRepository repository, ISolidtimeConnector solidtime, string databasePath,
        DatabaseConfig config, SolidtimeOAuthService? oauth = null)
    {
        _repository = repository;
        _solidtime = solidtime;
        _oauth = oauth ?? new SolidtimeOAuthService(new System.Net.Http.HttpClientHandler());
        _config = config;
        DatabasePath = databasePath;
        foreach (var recent in _config.LoadRecent())
            RecentDatabases.Add(recent);
        var settings = repository.Get();
        _loading = true;
        Host = settings.SolidtimeHost;
        Port = settings.SolidtimePort.ToString(CultureInfo.InvariantCulture);
        Database = settings.SolidtimeDatabase;
        User = settings.SolidtimeUser;
        Password = settings.SolidtimePassword;
        if (!string.IsNullOrWhiteSpace(settings.SolidtimeScript))
            Script = settings.SolidtimeScript;
        UseApi = settings.SolidtimeConnectionType.Equals("api", StringComparison.OrdinalIgnoreCase);
        ApiEndpoint = settings.SolidtimeApiEndpoint;
        UseOAuth = settings.SolidtimeAuthMode.Equals("oauth", StringComparison.OrdinalIgnoreCase);
        ApiToken = settings.SolidtimeApiToken;
        OAuthClientId = settings.SolidtimeOAuthClientId;
        OAuthOrganizationId = settings.SolidtimeApiOrganizationId;
        _oauthAccessToken = settings.SolidtimeOAuthAccessToken;
        _oauthRefreshToken = settings.SolidtimeOAuthRefreshToken;
        _oauthExpiresAt = settings.SolidtimeOAuthExpiresAt;
        SignedIn = !string.IsNullOrEmpty(_oauthAccessToken);
        SelectedTheme = AppSettings.InvoiceThemes.Contains(settings.InvoiceTheme)
            ? settings.InvoiceTheme
            : AppSettings.InvoiceThemes[0];
        AppTheme = AppSettings.AppThemes.Contains(settings.AppTheme) ? settings.AppTheme : "System";
        _loading = false;
        NextInvoiceNumberText = settings.NextInvoiceNumber.ToString(CultureInfo.InvariantCulture);
    }

    private bool Validate(out int port)
    {
        if (!int.TryParse(Port, NumberStyles.None, CultureInfo.InvariantCulture, out port))
        {
            StatusMessage = "Port must be a number.";
            return false;
        }
        if (UseApi && string.IsNullOrWhiteSpace(ApiEndpoint))
        {
            StatusMessage = "API endpoint is required for API mode.";
            return false;
        }
        return true;
    }

    /// <summary>Settings as the connectors see them: the persisted state, including the in-memory OAuth tokens.</summary>
    private SolidtimeSettings CurrentSettings(int port) => new(
        Host.Trim(), port, Database.Trim(), User.Trim(), Password, Script,
        UseApi ? SolidtimeConnectionMode.Api : SolidtimeConnectionMode.Database,
        ApiEndpoint.Trim(), UseOAuth ? SolidtimeAuthMode.OAuth : SolidtimeAuthMode.Token,
        ApiToken, OAuthClientId.Trim(), _oauthAccessToken, _oauthRefreshToken, _oauthExpiresAt,
        OAuthOrganizationId.Trim());

    private AppSettings ToAppSettings(int port) => new()
    {
        SolidtimeHost = Host.Trim(),
        SolidtimePort = port,
        SolidtimeDatabase = Database.Trim(),
        SolidtimeUser = User.Trim(),
        SolidtimePassword = Password,
        SolidtimeScript = Script,
        InvoiceTheme = SelectedTheme,
        AppTheme = AppTheme,
        SolidtimeConnectionType = UseApi ? "api" : "db",
        SolidtimeApiEndpoint = ApiEndpoint.Trim(),
        SolidtimeAuthMode = UseOAuth ? "oauth" : "token",
        SolidtimeApiToken = ApiToken,
        SolidtimeOAuthClientId = OAuthClientId.Trim(),
        SolidtimeOAuthAccessToken = _oauthAccessToken,
        SolidtimeOAuthRefreshToken = _oauthRefreshToken,
        SolidtimeOAuthExpiresAt = _oauthExpiresAt,
        SolidtimeApiOrganizationId = OAuthOrganizationId.Trim(),
    };

    [RelayCommand]
    private void Save()
    {
        if (!Validate(out var port))
            return;

        _repository.Save(ToAppSettings(port));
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
    private async Task TestConnectionAsync()
    {
        if (!Validate(out var port))
            return;

        // Token mode: the connector test needs an organization id, so discover the
        // organizations the personal token can see first (memberships need no org).
        if (UseApi && !UseOAuth)
        {
            try
            {
                // Network calls stay off the UI thread so the window doesn't freeze.
                var organizations = await Task.Run(() => _oauth.GetOrganizations(ApiEndpoint.Trim(), ApiToken.Trim()));
                if (organizations.Count == 0)
                {
                    StatusMessage = "This solidtime account belongs to no organizations.";
                    return;
                }
                LoadOrganizations(organizations);
                SaveCommand.Execute(null); // persist the selected organization
            }
            catch (Exception ex)
            {
                StatusMessage = $"Connection failed: could not list organizations with this token ({ex.Message}).";
                return;
            }
        }

        // Tests the saved settings so the tested state is the persisted state.
        SaveCommand.Execute(null);
        var error = await Task.Run(() => _solidtime.TestConnection(CurrentSettings(port)));
        if (error is not null)
        {
            StatusMessage = $"Connection failed: {error}";
            return;
        }

        StatusMessage = UseApi && !UseOAuth && Organizations.Count > 1
            ? "Connection succeeded. Pick the organization to bill from, then Save."
            : "Connection succeeded.";
    }

    [RelayCommand]
    private async Task SignInAsync()
    {
        if (string.IsNullOrWhiteSpace(ApiEndpoint) || string.IsNullOrWhiteSpace(OAuthClientId))
        {
            StatusMessage = "Enter the API endpoint and OAuth client ID before signing in.";
            return;
        }

        StatusMessage = "Waiting for solidtime sign-in…";
        try
        {
            var tokens = await Task.Run(() => _oauth.SignIn(ApiEndpoint.Trim(), OAuthClientId.Trim()));
            _oauthAccessToken = tokens.AccessToken;
            _oauthRefreshToken = tokens.RefreshToken;
            _oauthExpiresAt = tokens.ExpiresAt;
            SignedIn = true;

            var organizations = _oauth.GetOrganizations(ApiEndpoint.Trim(), tokens.AccessToken);
            LoadOrganizations(organizations);

            SaveCommand.Execute(null); // the tokens are only useful persisted
            StatusMessage = organizations.Count == 1
                ? $"Signed in to solidtime ({organizations[0].Name})."
                : "Signed in to solidtime. Pick the organization to bill from.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Sign-in failed: {ex.Message}";
        }
    }

    /// <summary>Fills the organization picker and selects the single org, the stored one, or the first.</summary>
    private void LoadOrganizations(IReadOnlyList<SolidtimeOrganization> organizations)
    {
        Organizations.Clear();
        foreach (var organization in organizations)
            Organizations.Add(organization);
        SelectedOrganization = organizations.Count == 1
            ? organizations[0]
            : organizations.FirstOrDefault(o => o.Id == OAuthOrganizationId) ?? organizations.FirstOrDefault();
    }

    public void SetStatus(string message) => StatusMessage = message;
}
