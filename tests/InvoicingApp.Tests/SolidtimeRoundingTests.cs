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
}
