using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace InvoicingApp;

/// <summary>True → the color passed as ConverterParameter; false → gray, so disabled
/// toolbar icons dim instead of keeping their accent color.</summary>
public sealed class EnabledColorConverter : IValueConverter
{
    private static readonly IBrush Disabled = new SolidColorBrush(Color.Parse("#9E9E9E"));
    private static readonly Dictionary<string, IBrush> Cache = [];

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true) return Disabled;
        var key = parameter as string ?? "#000000";
        if (!Cache.TryGetValue(key, out var brush))
            Cache[key] = brush = new SolidColorBrush(Color.Parse(key));
        return brush;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}