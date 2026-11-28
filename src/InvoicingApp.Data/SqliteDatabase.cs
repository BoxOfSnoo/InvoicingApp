using Microsoft.Data.Sqlite;

namespace InvoicingApp.Data;

/// <summary>Owns the SQLite file: creates it, applies pending migrations once, hands out connections.</summary>
public sealed class SqliteDatabase
{
    private readonly string _connectionString;

    public string Path { get; }

    public SqliteDatabase(string path)
    {
        Path = path;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        using var connection = Open();
        MigrationRunner.Apply(connection);
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON;";
        command.ExecuteNonQuery();
        return connection;
    }
}
