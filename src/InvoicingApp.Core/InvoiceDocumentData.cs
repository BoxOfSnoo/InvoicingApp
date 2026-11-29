namespace InvoicingApp.Core;

/// <summary>Everything the screen, PDF and Excel renderers need for one invoice.
/// All three consume the same InvoiceTotals so amounts match exactly.</summary>
public sealed record InvoiceDocumentData(
    BusinessProfile Profile,
    Customer Customer,
    Invoice Invoice,
    InvoiceTotals Totals)
{
    /// <summary>Customer terms win; the profile's default terms are the fallback.</summary>
    public string PaymentTermsText => Customer.PaymentTerms != "" ? Customer.PaymentTerms : Profile.PaymentTermsList.FirstOrDefault() ?? "";

    /// <summary>Label for one tax line, e.g. "HST (13%)". Registration numbers print in the footer instead.</summary>
    public static string TaxLabel(InvoiceTax tax) => $"{tax.Name} ({tax.Rate * 100:0.##}%)";

    /// <summary>One footer line per tax with a registration number, e.g. "HST registration: 84561 9270 RT0001".</summary>
    public IReadOnlyList<string> RegistrationLines =>
        Invoice.Taxes.Where(t => t.Registration != "").Select(t => $"{t.Name} registration: {t.Registration}").ToList();
}
