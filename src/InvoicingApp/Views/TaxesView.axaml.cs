using Avalonia.Controls;

namespace InvoicingApp.Views;

public partial class TaxesView : UserControl
{
    public TaxesView()
    {
        InitializeComponent();
        RateBox.TextChanging += (s, e) =>
        {
            var box = (TextBox)s!;
            var filtered = FilterNumeric(box.Text ?? "");
            if (filtered != box.Text)
                box.Text = filtered;
        };
    }

    private static string FilterNumeric(string text)
    {
        var chars = new char[text.Length];
        var count = 0;
        foreach (var c in text)
        {
            if (char.IsAsciiDigit(c) || (c == '.' && !text.AsSpan(0, count).Contains('.')))
                chars[count++] = c;
        }

        return new string(chars, 0, count);
    }
}
