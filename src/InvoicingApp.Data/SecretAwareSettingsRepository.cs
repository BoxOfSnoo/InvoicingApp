using Dapper;
using InvoicingApp.Core;

namespace InvoicingApp.Data;

/// <summary>Wraps the SQLite settings repository so solidtime credentials live in the OS
/// credential store instead of the database. Save writes the store first and only then the
/// (blanked) row, so a failing store refuses the save instead of dropping plaintext into SQLite.
/// Get overlays the stored secrets, migrating legacy plaintext once (store write + narrow
/// column UPDATE, never a full Save during a read).</summary>
public sealed class SecretAwareSettingsRepository(ISettingsRepository inner, ISecretStore store, SqliteDatabase db)
    : ISettingsRepository
{
    public AppSettings Get()
    {
        var settings = inner.Get();
        Migrate(settings, SecretKeys.SolidtimeDbPassword, settings.SolidtimePassword, "solidtime_password");
        Migrate(settings, SecretKeys.SolidtimeApiToken, settings.SolidtimeApiToken, "solidtime_api_token");
        Migrate(settings, SecretKeys.SolidtimeOAuthAccess, settings.SolidtimeOAuthAccessToken, "solidtime_oauth_access_token");
        Migrate(settings, SecretKeys.SolidtimeOAuthRefresh, settings.SolidtimeOAuthRefreshToken, "solidtime_oauth_refresh_token");
        settings.SolidtimePassword = store.Get(SecretKeys.SolidtimeDbPassword) ?? "";
        settings.SolidtimeApiToken = store.Get(SecretKeys.SolidtimeApiToken) ?? "";
        settings.SolidtimeOAuthAccessToken = store.Get(SecretKeys.SolidtimeOAuthAccess) ?? "";
        settings.SolidtimeOAuthRefreshToken = store.Get(SecretKeys.SolidtimeOAuthRefresh) ?? "";
        return settings;
    }

    public void Save(AppSettings settings)
    {
        // Store first: if any write fails, nothing reaches the database, so no plaintext copy exists.
        store.Set(SecretKeys.SolidtimeDbPassword, settings.SolidtimePassword);
        store.Set(SecretKeys.SolidtimeApiToken, settings.SolidtimeApiToken);
        store.Set(SecretKeys.SolidtimeOAuthAccess, settings.SolidtimeOAuthAccessToken);
        store.Set(SecretKeys.SolidtimeOAuthRefresh, settings.SolidtimeOAuthRefreshToken);
        settings.SolidtimePassword = "";
        settings.SolidtimeApiToken = "";
        settings.SolidtimeOAuthAccessToken = "";
        settings.SolidtimeOAuthRefreshToken = "";
        inner.Save(settings);
    }

    public void SetNextInvoiceNumber(int number) => inner.SetNextInvoiceNumber(number);

    private void Migrate(AppSettings settings, string key, string columnValue, string column)
    {
        if (string.IsNullOrEmpty(columnValue))
            return;
        if (store.Get(key) is null)
            store.Set(key, columnValue);
        // Blank even when the store already holds the key: an earlier migration may have died
        // between store.Set and this UPDATE, leaving plaintext residue that must be cleaned up.
        using var connection = db.Open();
        connection.Execute($"UPDATE settings SET {column} = '' WHERE id = 1");
    }
}
