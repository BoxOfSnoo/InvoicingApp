using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace InvoicingApp.Core;

/// <summary>
/// Remembers the last opened database path. Stored OUTSIDE any database
/// (chicken-and-egg: the pointer must be readable before opening one).
/// </summary>
public sealed class DatabaseConfig
{
    /// <summary>Most-recently-used database entries kept in config.json.</summary>
    private const int MaxRecent = 5;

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

    /// <summary>Recently used database paths, most recent first, with missing files dropped.</summary>
    public IReadOnlyList<string> LoadRecent() =>
        ReadRecent().Where(File.Exists).ToList();

    public void Save(string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
        var recent = new[] { databasePath }.Concat(ReadRecent()).Distinct().Take(MaxRecent).ToList();
        File.WriteAllText(_configPath, JsonSerializer.Serialize(new
        {
            DatabasePath = databasePath,
            RecentDatabases = recent,
        }));
    }

    /// <summary>Stored RecentDatabases array as-is; missing files are only pruned by LoadRecent.</summary>
    private List<string> ReadRecent()
    {
        try
        {
            if (!File.Exists(_configPath)) return [];
            using var doc = JsonDocument.Parse(File.ReadAllText(_configPath));
            if (!doc.RootElement.TryGetProperty("RecentDatabases", out var value)
                || value.ValueKind != JsonValueKind.Array)
                return [];
            return value.EnumerateArray()
                .Select(e => e.GetString())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!)
                .ToList();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
