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
    public void NoteLine_NeverAffectsTotals()
    {
        // A note carries stray qty/price values that must be ignored entirely.
        var note = new InvoiceLine { Kind = LineKind.Note, Description = "Thanks!", Quantity = 5, UnitPrice = 20 };
        var totals = InvoiceTotalsCalculator.Calculate([Line(2, 50), note, Line(1, 10)], []);
        Assert.Equal(110m, totals.Subtotal);
        Assert.Equal(110m, totals.GrandTotal);
    }

    [Fact]
    public void SubtotalLine_ShowsRunningTotal_AndStaysOutOfInvoiceTotals()
    {
        var lines = new List<InvoiceLine> { Line(1, 100) };
        var subtotalLine = new InvoiceLine { Kind = LineKind.Subtotal, Description = "Subtotal" };
        lines.Add(subtotalLine);
        lines.Add(Line(1, 10));

        var computed = InvoiceLineHierarchy.Compute(lines);
        Assert.Equal(100m, computed[1].Total);

        var totals = InvoiceTotalsCalculator.Calculate(lines, []);
        Assert.Equal(110m, totals.Subtotal);
        Assert.Equal(110m, totals.GrandTotal);
    }

    [Fact]
    public void NestedSubtotal_ShowsGroupRunningTotal()
    {
        // Dragged inside a group, the subtotal shows that group's lines so far (qty × the group's rate),
        // not the invoice-wide running total, and never joins the summary's quantity roll-up.
        var summary = new InvoiceLine { Description = "s", UnitPrice = 10m };
        var child1 = new InvoiceLine { Quantity = 2m, Level = 1 };
        var subtotalLine = new InvoiceLine { Kind = LineKind.Subtotal, Level = 1 };
        var child2 = new InvoiceLine { Quantity = 3m, Level = 1 };
        var plain = Line(1, 7);
        var lines = new[] { summary, child1, subtotalLine, child2, plain };

        var computed = InvoiceLineHierarchy.Compute(lines);

        Assert.Equal(20m, computed[2].Total);      // 2 × the group's rate 10
        Assert.Equal(5m, computed[0].Quantity);    // subtotal line stays out of the roll-up
        Assert.Equal(50m, computed[0].Total);
    }

    [Fact]
    public void NestedSubtotal_SecondGroupStartsFresh()
    {
        // Each group keeps its own running total: a subtotal in the second group must not
        // see the first group's children.
        var groupA = new InvoiceLine { Description = "a", UnitPrice = 10m };
        var childA = new InvoiceLine { Quantity = 2m, Level = 1 };
        var groupB = new InvoiceLine { Description = "b", UnitPrice = 4m };
        var childB = new InvoiceLine { Quantity = 3m, Level = 1 };
        var subtotalLine = new InvoiceLine { Kind = LineKind.Subtotal, Level = 1 };
        var lines = new[] { groupA, childA, groupB, childB, subtotalLine };

        var computed = InvoiceLineHierarchy.Compute(lines);

        Assert.Equal(12m, computed[4].Total);      // 3 × the second group's rate 4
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
        // Summary rate 56 × rolled qty 5 = 280; + plain line 1×10 → subtotal 290, never 300.
        var summary = new InvoiceLine { Description = "s", UnitPrice = 56m };
        var child1 = new InvoiceLine { Quantity = 2m, Level = 1 };
        var child2 = new InvoiceLine { Quantity = 3m, Level = 1 };
        var plain = Line(1, 10);
        var lines = new[] { summary, child1, child2, plain };

        var totals = InvoiceTotalsCalculator.Calculate(lines, [Tax("HST", 0.13m)]);
        InvoiceLineHierarchy.Apply(lines);   // for the editor's live values

        Assert.Equal(290m, totals.Subtotal);
        Assert.True(summary.IsSummary);
        Assert.Equal(5m, summary.DisplayQuantity);
        Assert.Equal(56m, summary.DisplayUnitPrice);        // the summary's own rate
        Assert.Equal(280m, summary.DisplayTotal);
        Assert.Equal(290m * 0.13m, totals.Taxes[0].Amount);
    }

    [Fact]
    public void NestedSummaries_RollUpThroughLevels()
    {
        // Inner summary: rate 30 × leaf qty 1 = 30. Outer: rate 20 × everything beneath (1 + 2) = 60;
        // + plain 1×5 → subtotal 65.
        var outer = new InvoiceLine { Description = "outer", UnitPrice = 20m };
        var inner = new InvoiceLine { Description = "inner", UnitPrice = 30m, Level = 1 };
        var leaf = new InvoiceLine { Quantity = 1m, Level = 2 };
        var direct = new InvoiceLine { Quantity = 2m, Level = 1 };
        var plain = Line(1, 5);
        var lines = new InvoiceLine[] { outer, inner, leaf, direct, plain };

        var totals = InvoiceTotalsCalculator.Calculate(lines, []);
        var computed = InvoiceLineHierarchy.Compute(lines);

        Assert.Equal(65m, totals.Subtotal);
        Assert.Equal(30m, computed[1].Total);       // inner = 1 × its rate 30
        Assert.Equal(1m, computed[1].Quantity);
        Assert.Equal(60m, computed[0].Total);        // outer = 3 × its rate 20
        Assert.Equal(3m, computed[0].Quantity);
        Assert.Equal(20m, computed[0].UnitPrice);
    }

    [Fact]
    public void Summary_RollsUpQtyPriceAndTotalForEachDetailLine()
    {
        // The summary's rate (50) times the rolled quantity (2 + 3 + 1) is its total.
        var summary = new InvoiceLine { Description = "s", UnitPrice = 50m };
        var children = new[]
        {
            new InvoiceLine { Quantity = 2m, Level = 1 },
            new InvoiceLine { Quantity = 3m, Level = 1 },
            new InvoiceLine { Quantity = 1m, Level = 1 },
        };
        var lines = new[] { summary }.Concat(children).ToArray();

        InvoiceLineHierarchy.Apply(lines);
        var computed = InvoiceLineHierarchy.Compute(lines);

        Assert.Equal(6m, summary.DisplayQuantity);              // 2 + 3 + 1
        Assert.Equal(300m, summary.DisplayTotal);              // 6 × the summary's rate 50
        Assert.Equal(50m, summary.DisplayUnitPrice);           // the summary's own rate
        Assert.Equal(2m, computed[1].Quantity);
        Assert.Equal(3m, computed[2].Quantity);
        Assert.Equal(1m, computed[3].Quantity);
    }

    [Fact]
    public void Summary_OwnQtyIgnoredWhenChildrenExist()
    {
        // A line holding qty 5 that gains children: only the children's 2 + 3 count.
        var summary = new InvoiceLine { Description = "s", Quantity = 5m, UnitPrice = 100m };
        var child1 = new InvoiceLine { Quantity = 2m, Level = 1 };
        var child2 = new InvoiceLine { Quantity = 3m, Level = 1 };

        var totals = InvoiceTotalsCalculator.Calculate([summary, child1, child2], []);

        Assert.Equal(500m, totals.Subtotal);
    }

    [Fact]
    public void OrphanedChildren_ReattachInsteadOfVanishing()
    {
        // Children whose summary was removed keep their level but no parent remains:
        // they clamp to the line above (first becomes main, its rate now the group's rate).
        // The clamped line is now a summary, so its own qty 2 no longer counts: 3 × 50.
        var child1 = new InvoiceLine { Quantity = 2m, UnitPrice = 50m, Level = 1 };
        var child2 = new InvoiceLine { Quantity = 3m, UnitPrice = 60m, Level = 1 };
        var lines = new[] { child1, child2 };

        var totals = InvoiceTotalsCalculator.Calculate(lines, []);
        InvoiceLineHierarchy.Apply(lines);

        Assert.Equal(150m, totals.Subtotal);       // children only: 3 × the clamped line's rate 50
        Assert.Equal(0, child1.Level);              // clamped to main level
        Assert.True(child1.IsSummary);              // child2 rolled into child1
    }

    [Fact]
    public void ZebraShading_AlternatesByUnit_ChildrenMatchSummary()
    {
        var summary = new InvoiceLine { Quantity = 0m, UnitPrice = 0m };
        var kidA = new InvoiceLine { Quantity = 1m, UnitPrice = 10m, Level = 1 };
        var kidB = new InvoiceLine { Quantity = 2m, UnitPrice = 20m, Level = 1 };
        var plain = Line(1, 100);
        var last = Line(1, 50);
        var lines = new[] { summary, kidA, kidB, plain, last };

        InvoiceLineHierarchy.Apply(lines);

        Assert.False(summary.IsShaded);            // first unit unshaded
        Assert.False(kidA.IsShaded);               // children share the summary's shade
        Assert.False(kidB.IsShaded);
        Assert.True(plain.IsShaded);                // second unit shaded
        Assert.False(last.IsShaded);                // third unit unshaded

        // Demoting plain into the summary's group repaints the tail: plain joins the
        // unshaded group and last becomes the shaded unit 2.
        plain.Level = 1;
        InvoiceLineHierarchy.Apply(lines);
        Assert.False(plain.IsShaded);               // now part of unit 1's group
        Assert.True(last.IsShaded);                 // now unit 2
        Assert.False(summary.IsShaded);             // unit 1 unchanged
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

    [Fact]
    public void FinalizedInvoice_WithEmptySnapshot_IgnoresCustomerTaxesAddedLater()
    {
        // Finalized with no taxes; the customer gains GST afterwards. The issued
        // document must keep its snapshot (empty = no taxes), not pick up the new one.
        var invoice = new Invoice { Status = InvoiceStatus.Finalized, CustomerId = 1, Lines = [Line(1, 100)] };
        var customer = new Customer { Name = "x", TaxIds = [1] };
        var definitions = new[] { new TaxDefinition { Id = 1, Name = "GST", Rate = 0.05m } };

        var totals = InvoiceTotalsCalculator.Calculate(invoice, customer, definitions);

        Assert.Empty(totals.Taxes);
        Assert.Equal(100m, totals.GrandTotal);
    }
}
