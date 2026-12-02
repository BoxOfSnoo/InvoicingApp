using System;
using System.IO;
using System.Text.Json;

namespace InvoicingApp.Core;

/// <summary>
/// Remembers the main window's placement between launches. Stored outside the invoice
/// database, next to DatabaseConfig's file: the window must be placed before any
/// database is opened. All values are DIPs (device-independent pixels), as consumed
/// by Avalonia's Window.Position/Width/Height.
/// </summary>
public sealed class WindowStateConfig
{
    public sealed record WindowBounds(double X, double Y, double Width, double Height, bool Maximized);

    private readonly string _statePath;

    public WindowStateConfig(string statePath) => _statePath = statePath;

    /// <summary>Last placement, or null when nothing usable is stored (first run, corrupt file).</summary>
    public WindowBounds? Load()
    {
        try
        {
            if (!File.Exists(_statePath)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(_statePath));
            var root = doc.RootElement;
            return new WindowBounds(
                root.GetProperty("X").GetDouble(),
                root.GetProperty("Y").GetDouble(),
                root.GetProperty("Width").GetDouble(),
                root.GetProperty("Height").GetDouble(),
                root.GetProperty("Maximized").GetBoolean());
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null; // fall back to the default placement; the next close overwrites the bad file
        }
    }

    public void Save(WindowBounds bounds)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
            File.WriteAllText(_statePath, JsonSerializer.Serialize(new
            {
                bounds.X, bounds.Y, bounds.Width, bounds.Height, bounds.Maximized,
            }));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            // Placement is cosmetic; losing it must never break closing the app.
        }
    }
}
