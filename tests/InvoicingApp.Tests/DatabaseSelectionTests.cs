using System.IO;
using System.Linq;
using System.Text;
using InvoicingApp.Core;
using InvoicingApp.Data;
using Xunit;

namespace InvoicingApp.Tests;

public class DatabaseSelectionTests : IDisposable
{
    private readonly string _dir = SqliteDatabaseTests.TempDbPath().Replace(".db", "-dir");

    public DatabaseSelectionTests() => System.IO.Directory.CreateDirectory(_dir);

    [Fact]
    public void Load_MissingFile_ReturnsDefault()
    {
        var config = new DatabaseConfig(Path.Combine(_dir, "config.json"));
        Assert.Equal(DatabaseConfig.DefaultPath, config.Load());
    }

    [Fact]
    public void Save_RoundTripsThroughLoad()
    {
        var config = new DatabaseConfig(Path.Combine(_dir, "config.json"));
        config.Save(@"C:\data\my-invoices.db");
        Assert.Equal(@"C:\data\my-invoices.db", config.Load());
    }

    [Fact]
    public void Load_CorruptJson_ReturnsDefault()
    {
        var configPath = Path.Combine(_dir, "config.json");
        File.WriteAllText(configPath, "{ not json");
        var config = new DatabaseConfig(configPath);
        Assert.Equal(DatabaseConfig.DefaultPath, config.Load());
    }

    [Fact]
    public void ChosenDatabase_FreshPath_CreatedWithSchemaAndUsable()
    {
        var config = new DatabaseConfig(Path.Combine(_dir, "config.json"));
        var dbPath = Path.Combine(_dir, "chosen.db");
        config.Save(dbPath);

        var opened = new DatabaseConfig(Path.Combine(_dir, "config.json")).Load();
        Assert.Equal(dbPath, opened);

        var db = new SqliteDatabase(opened);
        var customers = new SqliteCustomerRepository(db);
        customers.Add(new Customer
        {
            Name = "Acme",
            Email = "",
            Address = "",
            HourlyRate = 100,
            IsActive = true,
        });
        Assert.Single(customers.GetAll());
    }

    [Fact]
    public void ChosenDatabase_NotADatabaseFile_Rejected()
    {
        var bogus = Path.Combine(_dir, "bogus.db");
        File.WriteAllText(bogus, "definitely not sqlite" + new string('x', 200));
        Assert.ThrowsAny<Exception>(() => new SqliteDatabase(bogus));
    }

    private string MakeDb(string name)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void RecentDatabases_OrderedMostRecentFirst()
    {
        var config = new DatabaseConfig(Path.Combine(_dir, "config.json"));
        var a = MakeDb("a.db");
        var b = MakeDb("b.db");
        var c = MakeDb("c.db");
        config.Save(a);
        config.Save(b);
        config.Save(c);
        Assert.Equal(new[] { c, b, a }, config.LoadRecent());
    }

    [Fact]
    public void RecentDatabases_DuplicateMovesToTop()
    {
        var config = new DatabaseConfig(Path.Combine(_dir, "config.json"));
        var a = MakeDb("a.db");
        var b = MakeDb("b.db");
        var c = MakeDb("c.db");
        config.Save(a);
        config.Save(b);
        config.Save(c);
        config.Save(a);
        Assert.Equal(new[] { a, c, b }, config.LoadRecent());
    }

    [Fact]
    public void RecentDatabases_CappedAtFive()
    {
        var config = new DatabaseConfig(Path.Combine(_dir, "config.json"));
        var paths = Enumerable.Range(1, 7).Select(i => MakeDb($"{i}.db")).ToList();
        foreach (var path in paths)
            config.Save(path);
        Assert.Equal(new[] { paths[6], paths[5], paths[4], paths[3], paths[2] }, config.LoadRecent());
    }

    [Fact]
    public void LoadRecent_MissingFilesDropped()
    {
        var config = new DatabaseConfig(Path.Combine(_dir, "config.json"));
        var a = MakeDb("a.db");
        var b = MakeDb("b.db");
        config.Save(a);
        config.Save(b);
        File.Delete(a);
        Assert.Equal(new[] { b }, config.LoadRecent());
    }

    [Fact]
    public void LoadRecent_NoRecentField_EmptyList()
    {
        var configPath = Path.Combine(_dir, "config.json");
        File.WriteAllText(configPath, """{"DatabasePath":"my.db"}""");
        var config = new DatabaseConfig(configPath);
        Assert.Empty(config.LoadRecent());
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
