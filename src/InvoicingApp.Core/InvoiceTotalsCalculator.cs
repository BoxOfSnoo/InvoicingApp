using System;
using System.Collections.Generic;
using System.Linq;

namespace InvoicingApp.Core;

public sealed record InvoiceTotals(
    decimal Subtotal,
    IReadOnlyList<InvoiceTax> Taxes,
    decimal GrandTotal);

/// <summary>Single source of invoice arithmetic for screen, PDF and Excel.
/// Every tax is computed on the subtotal and rounded half-up (AwayFromZero) to 2 decimals; taxes never compound.</summary>
public static class InvoiceTotalsCalculator
{
    public static InvoiceTotals Calculate(IReadOnlyList<InvoiceLine> lines, IReadOnlyList<InvoiceTax> taxes)
    {
        // Children roll into their summary line; only main-level lines add to the subtotal.
        // Pure computation: no model properties are touched, so no change events fire.
        var computed = InvoiceLineHierarchy.Compute(lines);
        // Subtotal is rounded too so the printed columns add up exactly. Notes and subtotal
        // display lines never contribute.
        var subtotal = Round(computed
            .Where(c => c.Level == 0 && c.Line.Kind == LineKind.Normal)
            .Sum(c => c.Total));
        var applied = taxes.Select(t => new InvoiceTax
        {
            Name = t.Name,
            Rate = t.Rate,
            Registration = t.Registration,
            Amount = Round(subtotal * t.Rate),
        }).ToList();
        return new InvoiceTotals(subtotal, applied, subtotal + applied.Sum(t => t.Amount));
    }

    /// <summary>Taxes shown on a stored invoice. Finalized/paid invoices use only their
    /// finalization snapshot — an empty snapshot means no taxes, so taxes added to the
    /// customer later can never change an issued document. Drafts fall back to the
    /// customer's currently selected taxes.</summary>
    public static InvoiceTotals Calculate(Invoice invoice, Customer? customer, IReadOnlyList<TaxDefinition> definitions)
    {
        if (invoice.Taxes.Count > 0 || invoice.Status != InvoiceStatus.Draft)
            return Calculate(invoice.Lines, invoice.Taxes);
        var taxes = (customer?.TaxIds ?? [])
            .Select(id => definitions.FirstOrDefault(d => d.Id == id))
            .Where(d => d is not null)
            .Select(d => new InvoiceTax { Name = d!.Name, Rate = d.Rate, Registration = d.Registration })
            .ToList();
        return Calculate(invoice.Lines, taxes);
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
