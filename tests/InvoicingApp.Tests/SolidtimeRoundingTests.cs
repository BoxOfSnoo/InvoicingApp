using System.Globalization;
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
        Assert.Equal("Endpoint work", child.Description);
        Assert.Equal("Oct-27 – Endpoint work", child.DisplayText);

        // Unparseable date keeps the old single-text form with no Date field.
        Assert.Null(lines[2].Date);
        Assert.Equal("someday – Chat", lines[2].Description);
    }

    [Fact]
    public void Projection_ChildLinesCarrySolidtimeEntryId()
    {
        // Child lines keep the entry id for post-finalize tagging; summaries never carry one.
        var entries = new[]
        {
            new SolidtimeEntry("Website", "Oct 27", 2m, "Endpoint work", "02:00", 85m, "entry-1"),
            new SolidtimeEntry("Website", "Oct 28", 1m, "Chat", "01:00", 85m),
        };
        var lines = SolidtimeProjection.ToLines(entries, 85m);

        Assert.Null(lines[0].SolidtimeEntryId); // summary
        Assert.Equal("entry-1", lines[1].SolidtimeEntryId);
        Assert.Null(lines[2].SolidtimeEntryId); // entry without an id stays untaggable
    }

    // Audit #7: a "Mon DD" date that falls after today (e.g. December entries pulled in January)
    // gets its year clamped back instead of landing in the future. Tomorrow's date keeps the test
    // valid in any month; only the year is clamped, so month/day must survive.
    [Fact]
    public void Projection_FutureMonDD_DateIsClampedToPastYear()
    {
        var tomorrow = DateTime.Today.AddDays(1);
        var entries = new[]
        {
            new SolidtimeEntry("Website", tomorrow.ToString("MMM dd", CultureInfo.InvariantCulture), 1m, "Late work", "01:00", 85m),
        };

        var child = SolidtimeProjection.ToLines(entries, 85m)[1];

        Assert.NotNull(child.Date);
        Assert.Equal(tomorrow.Month, child.Date!.Value.Month);
        Assert.Equal(tomorrow.Day, child.Date!.Value.Day);
        Assert.True(child.Date <= DateOnly.FromDateTime(DateTime.Today));
    }

    // Multi-project selections get one summary per project, each with its own rate — not one blended summary.
    [Fact]
    public void Projection_MultipleProjects_SplitIntoGroups()
    {
        var entries = new[]
        {
            new SolidtimeEntry("Website", "Oct 27", 2m, "Endpoint work", "02:00", 85m),
            new SolidtimeEntry("Website", "Oct 28", 1m, "Chat", "01:00", 85m),
            new SolidtimeEntry("Mobile", "Oct 29", 1m, "Fix bug", "01:00", 100m),
        };
        var lines = SolidtimeProjection.ToLines(entries, 60m);

        Assert.Equal(new[] { "Website", "Mobile" }, lines.Where(l => l.Level == 0).Select(l => l.Description));
        Assert.Equal(85m, lines[0].UnitPrice);
        Assert.Equal(100m, lines[3].UnitPrice);
        // Each summary rolls up only its own children: 3h×85 = 255, 1h×100 = 100.
        var computed = InvoiceLineHierarchy.Compute(lines);
        Assert.Equal(255m, computed[0].Total);
        Assert.Equal(100m, computed[3].Total);
        // Children sit under their own project's summary.
        Assert.All(lines.Skip(1).Take(2), l => Assert.Equal(1, l.Level));
        Assert.Equal(1, lines[4].Level);
    }

    // Audit #6: the summary's blended rate is stored rounded to the 2 decimals documents print
    // (AwayFromZero), so printed qty × printed rate reproduces the printed line total to the cent.
    [Fact]
    public void Projection_BlendedRate_RoundsToPrintedCents()
    {
        var entries = new[]
        {
            new SolidtimeEntry("Website", "Oct 27", 2m, "Endpoint work", "02:00", 83.34m),
            new SolidtimeEntry("Website", "Oct 28", 1m, "Chat", "01:00", 97.06m),
        };
        var lines = SolidtimeProjection.ToLines(entries, 60m);
        var summary = lines[0];
        var computed = InvoiceLineHierarchy.Compute(lines)[0];

        // The exact blend (2×83.34 + 97.06)/3 is a repeating decimal — the projection must not
        // store it as-is, or the printed rate × qty misses the printed total by a cent.
        var exact = (2m * 83.34m + 1m * 97.06m) / 3m;
        Assert.NotEqual(exact, summary.UnitPrice);
        Assert.Equal(decimal.Round(exact, 2, MidpointRounding.AwayFromZero), summary.UnitPrice);

        // Multiply-back: qty × rate == total, already exact to the cent (no display drift).
        Assert.Equal(computed.Quantity * summary.UnitPrice, computed.Total);
        Assert.Equal(decimal.Round(computed.Total, 2, MidpointRounding.AwayFromZero), computed.Total);
    }
}
