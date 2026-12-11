using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace InvoicingApp;

/// <summary>Renders a tax rate fraction as a percent with up to 3 decimals and no trailing
/// zeros: Quebec rates like 9.975% keep the third decimal, 5% stays "5 %".</summary>
public sealed class TaxRateConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is decimal rate ? (rate * 100m).ToString("0.###", culture) + " %" : "";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}