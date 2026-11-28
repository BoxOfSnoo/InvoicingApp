using System;
using System.IO;
using System.Text.Json;

namespace InvoicingApp.Core;

/// <summary>
/// Remembers the last opened database path. Stored OUTSIDE any database
/// (chicken-and-egg: the pointer must be readable before opening one).
/// </summary>
public sealed class DatabaseConfig
{
    private readonly string _configPath;

    public DatabaseConfig(string configPath) => _configPath = configPath;

    /// <summary>Database used before the user has ever chosen one: launch working directory.</summary>
    public static string DefaultPath => Path.Combine(Environment.CurrentDirectory, "invoices.db");

    public string Load()
    {
        try
        {
            if (!File.Exists(_configPath)) return DefaultPath;
            using var doc = JsonDocument.Parse(File.ReadAllText(_configPath));
            var path = doc.RootElement.TryGetProperty("DatabasePath", out var value)
                ? value.GetString() : null;
            return string.IsNullOrWhiteSpace(path) ? DefaultPath : path;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return DefaultPath;
        }
    }

    public void Save(string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
        File.WriteAllText(_configPath, JsonSerializer.Serialize(new { DatabasePath = databasePath }));
    }
}
