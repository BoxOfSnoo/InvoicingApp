using System.Globalization;
using Avalonia;
using InvoicingApp;
using Xunit;

namespace InvoicingApp.Tests;

public class DecimalConverterTests
{
    private readonly DecimalConverter _converter = new();

    [Theory]
    [InlineData("2.5", 2.5)]
    [InlineData("10", 10)]
    public void ConvertBack_ParsesNumbers(string text, decimal expected)
    {
        Assert.Equal(expected, _converter.ConvertBack(text, typeof(decimal), null, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void ConvertBack_Empty_CoalescesToZero(string text)
    {
        Assert.Equal(0m, _converter.ConvertBack(text, typeof(decimal), null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ConvertBack_Null_CoalescesToZero()
    {
        Assert.Equal(0m, _converter.ConvertBack(null, typeof(decimal), null, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("abc")]
    public void ConvertBack_Garbage_LeavesSourceUnchanged(string text)
    {
        Assert.Equal(AvaloniaProperty.UnsetValue, _converter.ConvertBack(text, typeof(decimal), null, CultureInfo.InvariantCulture));
    }
}
