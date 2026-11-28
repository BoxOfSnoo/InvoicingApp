using System.Collections.Generic;

namespace InvoicingApp.Core;

/// <summary>One line with its rolled-up values: the exact amount, and for summaries the summed quantity and blended price.</summary>
public sealed record ComputedLine(InvoiceLine Line, bool IsSummary, decimal Total, decimal Quantity, decimal UnitPrice);

/// <summary>Outline hierarchy for invoice lines: a line followed by deeper lines is a summary line
/// whose quantity, unit price and total are rolled up from its children. Children never add to the subtotal.</summary>
public static class InvoiceLineHierarchy
{
    /// <summary>Pure roll-up over the lines: order and every input line preserved, nothing mutated.
    /// Plain lines carry their own qty × price; summary lines carry the exact sum of their children.</summary>
    public static IReadOnlyList<ComputedLine> Compute(IReadOnlyList<InvoiceLine> lines)
    {
        var result = new ComputedLine[lines.Count];
        var consumed = new bool[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            if (consumed[i])
                continue;
            var isSummary = i + 1 < lines.Count && lines[i + 1].Level > lines[i].Level;
            if (!isSummary)
            {
                result[i] = new ComputedLine(lines[i], false, lines[i].Total, lines[i].Quantity, lines[i].UnitPrice);
                continue;
            }
            RollUp(lines, i, result, consumed, out _);
        }
        return result;
    }

    /// <summary>Sets IsSummary/ComputedTotal and the display values for summary rows, for live editing.
    /// Raw quantity and unit price are never touched: children own their values and summaries derive from them.</summary>
    public static void Apply(IReadOnlyList<InvoiceLine> lines)
    {
        foreach (var computed in Compute(lines))
        {
            var line = computed.Line;
            line.IsSummary = computed.IsSummary;
            line.ComputedTotal = computed.IsSummary ? computed.Total : null;
            line.DisplayQuantity = computed.Quantity;
            line.DisplayUnitPrice = computed.UnitPrice;
        }
    }

    private static ComputedLine RollUp(IReadOnlyList<InvoiceLine> lines, int index, ComputedLine[] result, bool[] consumed, out int next)
    {
        var summary = lines[index];
        decimal total = 0, quantity = 0;
        var i = index + 1;
        while (i < lines.Count && lines[i].Level > summary.Level)
        {
            var childIndex = i;
            ComputedLine child;
            if (i + 1 < lines.Count && lines[i + 1].Level > lines[i].Level)
            {
                child = RollUp(lines, i, result, consumed, out var after);
                i = after;
            }
            else
            {
                child = new ComputedLine(lines[i], false, lines[i].Total, lines[i].Quantity, lines[i].UnitPrice);
                i++;
            }
            result[childIndex] = child;
            consumed[childIndex] = true;
            total += child.Total;
            quantity += child.Quantity;
        }
        var computedSummary = new ComputedLine(summary, true, total, quantity, quantity == 0 ? 0 : total / quantity);
        result[index] = computedSummary;
        next = i;
        return computedSummary;
    }
}
