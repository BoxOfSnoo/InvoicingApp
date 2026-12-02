using InvoicingApp.Core;
using Xunit;

namespace InvoicingApp.Tests;

public class SolidtimeRoundingTests
{
    // Up applies the 5-minute grace: anything up to 5 minutes rounds to zero.
    [Theory]
    [InlineData(13 * 60, 15, RoundingDirection.Up, "0.25")]     // 13 min → one quarter hour
    [InlineData(4 * 60, 15, RoundingDirection.Up, "0")]        // inside the grace window
    [InlineData(22 * 60, 15, RoundingDirection.Nearest, "0.25")] // 22 min is nearest to 15, not 30
    [InlineData(0, 15, RoundingDirection.Up, "0")]
    public void Round_MapsDurationsToIncrements(long seconds, int increment, RoundingDirection direction, string expected)
        => Assert.Equal(decimal.Parse(expected), SolidtimeRounding.Round(seconds, increment, direction));

    [Fact]
    public void Round_NoIncrement_PassesExactTimeThrough()
        => Assert.Equal(780m / 3600m, SolidtimeRounding.Round(13 * 60, 0, RoundingDirection.Up));

    [Fact]
    public void Projection_ChildLineStoresEntryDate()
    {
        var entries = new[]
        {
            new SolidtimeEntry("Website", "Oct 27", 2m, "Endpoint work", "02:00", 85m),
            new SolidtimeEntry("Website", "someday", 1m, "Chat", "01:00", 85m),
        };
        var lines = SolidtimeProjection.ToLines(entries, 85m);

        var child = lines[1];
        Assert.Equal(new DateOnly(DateTime.Today.Year, 10, 27), child.Date);
        Assert.Equal("Endpoint work (02:00)", child.Description);
        Assert.Equal("Oct-27 – Endpoint work (02:00)", child.DisplayText);

        // Unparseable date keeps the old single-text form with no Date field.
        Assert.Null(lines[2].Date);
        Assert.Equal("someday – Chat (01:00)", lines[2].Description);
    }
}
