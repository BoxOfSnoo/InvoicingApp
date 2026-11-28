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
    [InlineData("abc")]
    public void ConvertBack_EmptyOrGarbage_LeavesSourceUnchanged(string text)
    {
        Assert.Equal(AvaloniaProperty.UnsetValue, _converter.ConvertBack(text, typeof(decimal), null, CultureInfo.InvariantCulture));
    }
}
