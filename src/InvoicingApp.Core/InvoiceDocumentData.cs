namespace InvoicingApp.Core;

/// <summary>Everything the screen, PDF and Excel renderers need for one invoice.
/// All three consume the same InvoiceTotals so amounts match exactly.</summary>
public sealed record InvoiceDocumentData(
    BusinessProfile Profile,
    Customer Customer,
    Invoice Invoice,
    InvoiceTotals Totals,
    IReadOnlyList<TaxDefinition>? TaxDefinitions = null)
{
    /// <summary>Customer terms win; the profile's default terms are the fallback.</summary>
    public string PaymentTermsText => Customer.PaymentTerms != "" ? Customer.PaymentTerms : Profile.PaymentTermsList.FirstOrDefault() ?? "";

    /// <summary>Label for one tax line, e.g. "HST (13%)". Registration numbers print in the footer instead.</summary>
    public static string TaxLabel(InvoiceTax tax) => $"{tax.Name} ({tax.Rate * 100:0.##}%)";

    /// <summary>Footer registration lines: taxes flagged always-show print on every invoice, even when not
    /// applied; applied taxes print dynamically unless their number is already printed by an always-show tax.
    /// Read from the applied taxes, so drafts (no finalization snapshot yet) print them too.</summary>
    public IReadOnlyList<string> RegistrationLines
    {
        get
        {
            var definitions = TaxDefinitions ?? [];
            var lines = new List<string>();
            var printed = new HashSet<string>();
            foreach (var tax in definitions.Where(d => d.AlwaysShowOnInvoice && d.Registration != ""))
            {
                printed.Add(tax.Registration);
                lines.Add($"{Label(tax.Name, tax.RegistrationLabel)} registration: {tax.Registration}");
            }
            foreach (var tax in Totals.Taxes.Where(t => t.Registration != "" && printed.Add(t.Registration)))
            {
                var definition = definitions.FirstOrDefault(d => d.Name == tax.Name && d.Registration == tax.Registration);
                lines.Add($"{Label(tax.Name, definition?.RegistrationLabel ?? "")} registration: {tax.Registration}");
            }
            return lines;
        }
    }

    private static string Label(string name, string label) => label != "" ? label : name;
}
