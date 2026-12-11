using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using InvoicingApp.Core;

namespace InvoicingApp;

/// <summary>Converts between decimal and currency text using the current culture's currency symbol
/// (e.g. "$100.00"). Pair with UpdateSourceTrigger=LostFocus on editable boxes so the formatted text
/// is not re-applied mid-typing. An empty or unparseable box leaves the source unchanged (UnsetValue).</summary>
public class CurrencyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            decimal d => CurrencyText.Format(d),
            null => "",
            _ => value.ToString() ?? "",
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        // shortcut: an empty box must push 0, not UnsetValue — Avalonia flags UnsetValue on a
        // TwoWay source update as a validation error shown on the TextBox.
        if (value is not string text || string.IsNullOrWhiteSpace(text))
            return 0m;

        return CurrencyText.TryParse(text, out var parsed) ? parsed : AvaloniaProperty.UnsetValue;
    }
}