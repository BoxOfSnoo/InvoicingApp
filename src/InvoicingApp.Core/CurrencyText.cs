using System.Globalization;

namespace InvoicingApp.Core;

/// <summary>Money formatting for the app's single supported currency. Amounts are shown with the
/// current culture's currency symbol and decimal places (e.g. "$100.00"), so the display follows the
/// machine's locale. There is no currency selection — one currency is supported for now.</summary>
public static class CurrencyText
{
    /// <summary>Formats an amount as currency text, e.g. "$100.00".</summary>
    public static string Format(decimal value) => value.ToString("C", CultureInfo.CurrentCulture);

    /// <summary>Parses money text, tolerating the currency symbol and grouping that <see cref="Format"/>
    /// adds. Current culture first so text this class formatted round-trips; invariant is the fallback
    /// for plain numbers typed on a machine whose locale uses a different decimal separator.</summary>
    public static bool TryParse(string? text, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var symbol = CultureInfo.CurrentCulture.NumberFormat.CurrencySymbol;
        var cleaned = string.IsNullOrEmpty(symbol) ? text.Trim() : text.Replace(symbol, "").Trim();
        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.CurrentCulture, out value)
            || decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Excel number-format code that shows money with the current culture's currency symbol,
    /// e.g. <c>"$"#,##0.00</c>. Falls back to a plain 2-decimal format when the locale has no symbol.</summary>
    public static string ExcelCurrencyFormat
    {
        get
        {
            var nf = CultureInfo.CurrentCulture.NumberFormat;
            if (string.IsNullOrEmpty(nf.CurrencySymbol)) return "0.00";
            var fraction = nf.CurrencyDecimalDigits > 0 ? "." + new string('0', nf.CurrencyDecimalDigits) : "";
            return $"\"{nf.CurrencySymbol}\"#,##0{fraction}";
        }
    }
}