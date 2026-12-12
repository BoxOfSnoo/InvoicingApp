using System.Globalization;
using InvoicingApp.Core;
using Xunit;

namespace InvoicingApp.Tests;

// Shares the "Culture" collection with TaxesViewModelTests: both mutate process-wide CurrentCulture.
[Collection("Culture")]
public class CurrencyTextTests
{
    [Fact]
    public void Format_TryParse_RoundTrips()
    {
        Assert.True(CurrencyText.TryParse(CurrencyText.Format(1234.5m), out var value));
        Assert.Equal(1234.5m, value);
    }

    [Fact]
    public void TryParse_Blank_Fails()
    {
        Assert.False(CurrencyText.TryParse("  ", out _));
        Assert.False(CurrencyText.TryParse(null, out _));
    }

    [Fact]
    public void TryParse_GroupedNumber_ReadsCurrentCultureFirst()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            // de-DE: "." groups thousands, so "1.234" is one thousand two hundred thirty-four.
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.True(CurrencyText.TryParse("1.234", out var value));
            Assert.Equal(1234m, value);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
