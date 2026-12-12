using InvoicingApp.Core;
using InvoicingApp.Data;
using Xunit;

namespace InvoicingApp.Tests;

public class SecretAwareSettingsTests
{
    private sealed class FakeSecretStore : ISecretStore
    {
        public readonly Dictionary<string, string> Secrets = [];
        public bool FailOnSet;

        public string? Get(string key) => Secrets.TryGetValue(key, out var value) ? value : null;

        public void Set(string key, string value)
        {
            if (FailOnSet) throw new InvalidOperationException("the OS credential store is unavailable");
            Secrets[key] = value;
        }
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
    public void Save_RoutesSecretsToStoreAndLeavesColumnsEmpty()
    {
        var (repo, inner, store, path) = Create();
        repo.Save(new AppSettings
        {
            SolidtimeHost = "solidtime.local",
            SolidtimePassword = "db-secret",
            SolidtimeApiToken = "api-secret",
            SolidtimeOAuthAccessToken = "oauth-access",
            SolidtimeOAuthRefreshToken = "oauth-refresh",
        });

        Assert.Equal("db-secret", store.Secrets[SecretKeys.SolidtimeDbPassword]);
        Assert.Equal("api-secret", store.Secrets[SecretKeys.SolidtimeApiToken]);
        Assert.Equal("oauth-access", store.Secrets[SecretKeys.SolidtimeOAuthAccess]);
        Assert.Equal("oauth-refresh", store.Secrets[SecretKeys.SolidtimeOAuthRefresh]);
        // What landed in the database holds no secrets, and non-secret fields still round-trip.
        var stored = inner.Get();
        Assert.Equal("", stored.SolidtimePassword);
        Assert.Equal("", stored.SolidtimeApiToken);
        Assert.Equal("", stored.SolidtimeOAuthAccessToken);
        Assert.Equal("", stored.SolidtimeOAuthRefreshToken);
        Assert.Equal("solidtime.local", stored.SolidtimeHost);
        try { File.Delete(path); } catch { }
    }

    [Fact]
    public void Get_OverlaysStoreSecretsOntoTheRow()
    {
        var (repo, inner, store, path) = Create();
        inner.Save(new AppSettings { SolidtimeHost = "h" });
        store.Set(SecretKeys.SolidtimeDbPassword, "from-store");

        var settings = repo.Get();

        Assert.Equal("from-store", settings.SolidtimePassword);
        Assert.Equal("h", settings.SolidtimeHost); // non-secret fields pass through
        try { File.Delete(path); } catch { }
    }

    [Fact]
    public void Get_MigratesLegacyPlaintextOnce()
    {
        var (repo, inner, _, path) = Create();
        inner.Save(new AppSettings { SolidtimePassword = "legacy-secret" });

        var settings = repo.Get();

        Assert.Equal("legacy-secret", settings.SolidtimePassword); // value survives, now via the store
        Assert.Equal("", inner.Get().SolidtimePassword); // and the column is cleared
        try { File.Delete(path); } catch { }
    }

    [Fact]
    public void Save_NullSecretStore_RefusesAndWritesNothing()
    {
        var path = SqliteDatabaseTests.TempDbPath();
        var db = new SqliteDatabase(path);
        var inner = new SqliteSettingsRepository(db);
        var repo = new SecretAwareSettingsRepository(inner, new NullSecretStore(), db);
        inner.Save(new AppSettings { SolidtimeHost = "before" });

        var ex = Assert.Throws<InvalidOperationException>(() =>
            repo.Save(new AppSettings { SolidtimeHost = "after", SolidtimePassword = "nope" }));

        // The message must admit nothing was saved; it may not claim non-secret settings went through.
        Assert.Contains("nothing could be saved", ex.Message);
        Assert.DoesNotContain("Non-secret settings were saved", ex.Message);
        Assert.Equal("before", inner.Get().SolidtimeHost);
        try { File.Delete(path); } catch { }
    }

    [Fact]
    public void Save_StoreFailure_RefusesWithNoDatabaseWrite()
    {
        var (repo, inner, store, path) = Create();
        inner.Save(new AppSettings { SolidtimeHost = "before" });
        store.FailOnSet = true;

        Assert.Throws<InvalidOperationException>(() =>
            repo.Save(new AppSettings { SolidtimeHost = "after", SolidtimePassword = "nope" }));

        // The refused save changed nothing — plaintext never reached the database.
        Assert.Equal("before", inner.Get().SolidtimeHost);
        Assert.Equal("", inner.Get().SolidtimePassword);
        try { File.Delete(path); } catch { }
    }
}
