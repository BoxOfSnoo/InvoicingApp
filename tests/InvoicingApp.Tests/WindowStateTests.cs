using System;
using System.Collections.Generic;
using System.IO;
using InvoicingApp.Core;
using Xunit;

namespace InvoicingApp.Tests;

public class WindowStateTests
{
    private static string TempStatePath() =>
        Path.Combine(Path.GetTempPath(), $"window-state-{Guid.NewGuid():N}.json");

    [Fact]
    public void SaveLoad_RoundTripsBounds()
    {
        var path = TempStatePath();
        var config = new WindowStateConfig(path);
        var bounds = new WindowStateConfig.WindowBounds(100.5, 200.25, 1200, 800, Maximized: false);

        config.Save(bounds);

        Assert.Equal(bounds, config.Load());
        try { File.Delete(path); } catch { }
    }

    [Fact]
    public void Load_MissingOrCorruptFile_ReturnsNull()
    {
        var path = TempStatePath();
        Assert.Null(new WindowStateConfig(path).Load()); // never saved

        File.WriteAllText(path, "{ not json");
        Assert.Null(new WindowStateConfig(path).Load()); // corrupt falls back
        try { File.Delete(path); } catch { }
    }

    private static readonly IReadOnlyList<(double, double, double, double)> TwoMonitors =
        [(0, 0, 1920, 1040), (1920, 0, 1280, 1040)];

    [Fact]
    public void IsOnScreen_RectOnAnyMonitor_Passes()
    {
        // Saved on the second monitor while it still exists.
        Assert.True(WindowPlacement.IsOnScreen(2200, 100, 800, 600, TwoMonitors));
    }

    [Fact]
    public void IsOnScreen_UnpluggedMonitor_Fails()
    {
        // Saved on the second monitor; only the primary remains.
        Assert.False(WindowPlacement.IsOnScreen(2200, 100, 800, 600,
            new (double, double, double, double)[] { (0, 0, 1920, 1040) }));
    }

    [Fact]
    public void IsOnScreen_TouchingEdge_CountsAsVisible()
    {
        // Right edge flush with the primary's right edge: at least a sliver is on screen.
        Assert.True(WindowPlacement.IsOnScreen(1520, 100, 400, 600, TwoMonitors));
    }

    [Fact]
    public void IsOnScreen_NoMonitors_Fails()
    {
        Assert.False(WindowPlacement.IsOnScreen(100, 100, 800, 600,
            new (double, double, double, double)[] { }));
    }
}
