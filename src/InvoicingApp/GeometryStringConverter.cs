using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace InvoicingApp;

/// <summary>Converts an SVG path-data string (kept in Core, which cannot reference Avalonia) into geometry.</summary>
public sealed class GeometryStringConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string path ? StreamGeometry.Parse(path) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
