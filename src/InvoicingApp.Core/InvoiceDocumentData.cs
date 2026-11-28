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

    /// <summary>Label for one tax line, e.g. "HST (No. 12345)" when a registration is set.</summary>
    public static string TaxLabel(InvoiceTax tax) =>
        tax.Registration == "" ? tax.Name : $"{tax.Name} (No. {tax.Registration})";
}
