using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace InvoicingApp;

/// <summary>Converts between decimal and text; an empty or unparseable box leaves the source value
/// unchanged (UnsetValue) instead of raising a binding conversion error.</summary>
public class DecimalConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value?.ToString() ?? "";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = value as string;
        if (string.IsNullOrWhiteSpace(text))
        {
            return AvaloniaProperty.UnsetValue;
        }

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var invariant)
            || decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out invariant))
        {
            return invariant;
        }

        return AvaloniaProperty.UnsetValue;
    }
}
