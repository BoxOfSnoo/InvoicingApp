using InvoicingApp.Core;
using Xunit;

namespace InvoicingApp.Tests;

public class InvoiceTotalsCalculatorTests
{
    private static InvoiceLine Line(decimal qty, decimal price) => new() { Description = "x", Quantity = qty, UnitPrice = price };
    private static InvoiceTax Tax(string name, decimal rate, string registration = "") =>
        new() { Name = name, Rate = rate, Registration = registration };

    [Fact]
    public void SingleTax_ComputedOnSubtotal()
    {
        var totals = InvoiceTotalsCalculator.Calculate([Line(10, 100)], [Tax("HST", 0.13m)]);
        Assert.Equal(1000m, totals.Subtotal);
        var tax = Assert.Single(totals.Taxes);
        Assert.Equal("HST", tax.Name);
        Assert.Equal(130m, tax.Amount);
        Assert.Equal(1130m, totals.GrandTotal);
    }

    [Fact]
    public void MultipleTaxes_NeverCompound()
    {
        // Both taxes apply to the subtotal: 100 → 5.00 + 7.00 → 112.00.
        var totals = InvoiceTotalsCalculator.Calculate(
            [Line(1, 100)], [Tax("GST", 0.05m), Tax("PST", 0.07m)]);
        Assert.Equal(5m, totals.Taxes[0].Amount);
        Assert.Equal(7m, totals.Taxes[1].Amount);
        Assert.Equal(112m, totals.GrandTotal);
    }

    [Fact]
    public void EmptyInvoice_AllZero()
    {
        var totals = InvoiceTotalsCalculator.Calculate([], [Tax("HST", 0.13m)]);
        Assert.Equal(0m, totals.Subtotal);
        Assert.Equal(0m, Assert.Single(totals.Taxes).Amount);
        Assert.Equal(0m, totals.GrandTotal);
    }

    [Fact]
    public void NoTaxes_ValidZeroTaxTotals()
    {
        var totals = InvoiceTotalsCalculator.Calculate([Line(1, 100)], []);
        Assert.Empty(totals.Taxes);
        Assert.Equal(100m, totals.GrandTotal);
    }

    [Fact]
    public void Rounding_HalfUpAwayFromZero()
    {
        // 100.005 rounds up to 100.01 under half-up; 13% of 100.01 = 13.0013 → 13.00
        var totals = InvoiceTotalsCalculator.Calculate([Line(1, 100.005m)], [Tax("HST", 0.13m)]);
        Assert.Equal(100.01m, totals.Subtotal);
        Assert.Equal(13.00m, totals.Taxes[0].Amount);
        Assert.Equal(113.01m, totals.GrandTotal);
    }

    [Fact]
    public void Rounding_NegativeHalfRoundsAwayFromZero()
    {
        // 1.005 → 1.01 even though the midpoint is at 1.005 exactly.
        var totals = InvoiceTotalsCalculator.Calculate([Line(0.25m, 4.02m)], [Tax("HST", 0m)]);
        Assert.Equal(1.01m, totals.Subtotal);
    }

    [Fact]
    public void MultipleLines_SummedBeforeTax()
    {
        var totals = InvoiceTotalsCalculator.Calculate(
            [Line(1.5m, 100m), Line(0.25m, 40m)], [Tax("GST", 0.05m), Tax("PST", 0.07m)]);
        Assert.Equal(160m, totals.Subtotal);
        Assert.Equal(8m, totals.Taxes[0].Amount);
        Assert.Equal(11.20m, totals.Taxes[1].Amount);
        Assert.Equal(179.20m, totals.GrandTotal);
    }

    [Fact]
    public void SummaryLine_RollsUpChildren_ExcludedFromSubtotal()
    {
        // Summary (2×50 + 3×60 = 280) + plain line 1×10 → subtotal 290, never 300.
        var summary = new InvoiceLine { Description = "s" };
        var child1 = new InvoiceLine { Quantity = 2m, UnitPrice = 50m, Level = 1 };
        var child2 = new InvoiceLine { Quantity = 3m, UnitPrice = 60m, Level = 1 };
        var plain = Line(1, 10);
        var lines = new[] { summary, child1, child2, plain };

        var totals = InvoiceTotalsCalculator.Calculate(lines, [Tax("HST", 0.13m)]);
        InvoiceLineHierarchy.Apply(lines);   // for the editor's live values

        Assert.Equal(290m, totals.Subtotal);
        Assert.True(summary.IsSummary);
        Assert.Equal(5m, summary.DisplayQuantity);
        Assert.Equal(56m, summary.DisplayUnitPrice);        // blended 280 / 5
        Assert.Equal(280m, summary.DisplayTotal);
        Assert.Equal(290m * 0.13m, totals.Taxes[0].Amount);
    }

    [Fact]
    public void NestedSummaries_RollUpThroughLevels()
    {
        // Outer summary: nested summary (1×30) + direct child (2×10) = 50; plus plain 1×5 → subtotal 55.
        var outer = new InvoiceLine { Description = "outer" };
        var inner = new InvoiceLine { Description = "inner", Level = 1 };
        var leaf = new InvoiceLine { Quantity = 1m, UnitPrice = 30m, Level = 2 };
        var direct = new InvoiceLine { Quantity = 2m, UnitPrice = 10m, Level = 1 };
        var plain = Line(1, 5);
        var lines = new InvoiceLine[] { outer, inner, leaf, direct, plain };

        var totals = InvoiceTotalsCalculator.Calculate(lines, []);
        var computed = InvoiceLineHierarchy.Compute(lines);

        Assert.Equal(55m, totals.Subtotal);
        Assert.Equal(30m, computed[1].Total);       // inner summary = its leaf
        Assert.Equal(1m, computed[1].Quantity);
        Assert.Equal(50m, computed[0].Total);        // outer = inner + direct
        Assert.Equal(3m, computed[0].Quantity);
        Assert.Equal(50m / 3m, computed[0].UnitPrice);
    }

    [Fact]
    public void Invoice_UsesSnapshotOverLiveCustomerTaxes()
    {
        var invoice = new Invoice
        {
            CustomerId = 1,
            Taxes = [Tax("HST", 0.15m)],
            Lines = [Line(1, 100)],
        };
        var customer = new Customer { Name = "x", TaxIds = [2, 3] };
        var definitions = new[]
        {
            new TaxDefinition { Id = 2, Name = "GST", Rate = 0.05m },
            new TaxDefinition { Id = 3, Name = "PST", Rate = 0.07m },
        };

        var totals = InvoiceTotalsCalculator.Calculate(invoice, customer, definitions);

        var tax = Assert.Single(totals.Taxes);
        Assert.Equal("HST", tax.Name);
        Assert.Equal(15m, tax.Amount);
    }

    [Fact]
    public void DraftInvoice_FallsBackToCustomerTaxes()
    {
        var invoice = new Invoice { CustomerId = 1, Lines = [Line(1, 100)] };
        var customer = new Customer { Name = "x", TaxIds = [1, 99] }; // 99 does not exist
        var definitions = new[] { new TaxDefinition { Id = 1, Name = "HST", Rate = 0.13m } };

        var totals = InvoiceTotalsCalculator.Calculate(invoice, customer, definitions);

        var tax = Assert.Single(totals.Taxes);
        Assert.Equal(13m, tax.Amount);
    }
}
