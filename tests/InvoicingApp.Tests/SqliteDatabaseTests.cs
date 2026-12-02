using InvoicingApp.Data;
using Microsoft.Data.Sqlite;

namespace InvoicingApp.Tests;

public sealed class SqliteDatabaseTests : IDisposable
{
    private readonly string _path = TempDbPath();

    public static string TempDbPath() =>
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"invoices-test-{Guid.NewGuid():N}.db");

    [Fact]
    public void FreshStart_CreatesSchema()
    {
        var db = new SqliteDatabase(_path);
        using var connection = db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('business_profile', 'customers', 'invoices', 'invoice_lines', 'settings', '_schema_migrations', 'taxes', 'customer_taxes', 'invoice_taxes')";
        Assert.Equal(9L, (long)command.ExecuteScalar()!);
    }

    [Fact]
    public void SecondRun_AppliesNothing()
    {
        new SqliteDatabase(_path);
        var db = new SqliteDatabase(_path);
        using var connection = db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM _schema_migrations";
        Assert.Equal(10L, (long)command.ExecuteScalar()!);
    }

    [Fact]
    public void MigrationOnStartup_PreservesData()
    {
        var db = new SqliteDatabase(_path);
        using (var connection = db.Open())
        {
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO customers (name) VALUES ('Acme')";
            command.ExecuteNonQuery();
        }

        var db2 = new SqliteDatabase(_path);
        using (var connection = db2.Open())
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM customers WHERE name = 'Acme'";
            Assert.Equal(1L, (long)command.ExecuteScalar()!);
        }
    }

    public void Dispose()
    {
        try { File.Delete(_path); } catch { }
    }
}
