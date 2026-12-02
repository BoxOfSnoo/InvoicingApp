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
        // shortcut: an empty box must push 0, not UnsetValue — Avalonia flags UnsetValue on a
        // TwoWay source update as a validation error shown on the TextBox.
        if (value is not string text || string.IsNullOrWhiteSpace(text))
            return 0m;

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var invariant)
            || decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out invariant))
        {
            return invariant;
        }

        return AvaloniaProperty.UnsetValue;
    }
}

/// <summary>Converts between the line's DateOnly? and the picker's DateTime?.</summary>
public class DateOnlyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => (value as DateOnly?)?.ToDateTime(TimeOnly.MinValue);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => (value as DateTime?) is { } date ? DateOnly.FromDateTime(date) : (DateOnly?)null;
}
