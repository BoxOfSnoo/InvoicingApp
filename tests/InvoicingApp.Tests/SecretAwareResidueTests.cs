using InvoicingApp.Core;
using InvoicingApp.Data;
using Xunit;

namespace InvoicingApp.Tests;

/// <summary>Covers the self-heal path: plaintext residue left in the settings column when an
/// earlier migration stored the secret but died before blanking the column.</summary>
public class SecretAwareResidueTests
{
    private sealed class FakeSecretStore : ISecretStore
    {
        public readonly Dictionary<string, string> Secrets = [];

        public string? Get(string key) => Secrets.TryGetValue(key, out var value) ? value : null;

        public void Set(string key, string value) => Secrets[key] = value;
    }

    private static (SecretAwareSettingsRepository Repo, SqliteSettingsRepository Inner, FakeSecretStore Store, string Path) Create()
    {
        var path = SqliteDatabaseTests.TempDbPath();
        var db = new SqliteDatabase(path);
        var inner = new SqliteSettingsRepository(db);
        var store = new FakeSecretStore();
        return (new SecretAwareSettingsRepository(inner, store, db), inner, store, path);
    }

    [Fact]
    public void Get_BlanksLegacyResidue_WhenStoreAlreadyHoldsTheSecret()
    {
        // Residue state: the secret is in the store, but the column still holds plaintext.
        var (repo, inner, store, path) = Create();
        inner.Save(new AppSettings { SolidtimePassword = "legacy-secret" });
        store.Set(SecretKeys.SolidtimeDbPassword, "rotated-secret");

        var settings = repo.Get();

        Assert.Equal("rotated-secret", settings.SolidtimePassword); // the store value wins
        Assert.Equal("", inner.Get().SolidtimePassword); // residue blanked on read
        try { File.Delete(path); } catch { }
    }

    [Fact]
    public void Get_ResidueCleanupIsIdempotent()
    {
        var (repo, inner, store, path) = Create();
        inner.Save(new AppSettings { SolidtimeApiToken = "legacy-token" });
        store.Set(SecretKeys.SolidtimeApiToken, "current-token");

        repo.Get();
        var after = repo.Get();

        Assert.Equal("current-token", after.SolidtimeApiToken);
        Assert.Equal("", inner.Get().SolidtimeApiToken);
        try { File.Delete(path); } catch { }
    }
}