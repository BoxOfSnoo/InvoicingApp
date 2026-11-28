using System.IO;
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

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
