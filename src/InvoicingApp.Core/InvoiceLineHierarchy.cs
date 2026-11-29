using System;
using System.Collections.Generic;

namespace InvoicingApp.Core;

/// <summary>One line with its rolled-up values: the effective level, the exact amount,
/// and for summaries the summed quantity and the summary's own rate.</summary>
public sealed record ComputedLine(InvoiceLine Line, int Level, bool IsSummary, decimal Total, decimal Quantity, decimal UnitPrice);

/// <summary>Outline hierarchy for invoice lines: a line followed by deeper lines is a summary line
/// whose quantity is rolled up from its children only (its own quantity is ignored) and whose unit price
/// is the rate — total = quantity × rate. Children carry no rate and never add to the subtotal.
/// Note lines are pure comments; subtotal lines
/// display the running total of the main lines above them. Neither kind ever adds to the subtotal.</summary>
public static class InvoiceLineHierarchy
{
    /// <summary>Pure roll-up over the lines: order and every input line preserved, nothing mutated.
    /// Levels are normalized (a line is never deeper than one below the line above), so orphaned
    /// children reattach to the line above instead of silently vanishing from the subtotal.</summary>
    public static IReadOnlyList<ComputedLine> Compute(IReadOnlyList<InvoiceLine> lines)
    {
        var result = new ComputedLine[lines.Count];
        var consumed = new bool[lines.Count];
        var level = EffectiveLevels(lines);
        var runningMain = 0m;
        for (var i = 0; i < lines.Count; i++)
        {
            if (consumed[i])
                continue;
            if (lines[i].Kind == LineKind.Subtotal)
            {
                result[i] = new ComputedLine(lines[i], level[i], false, runningMain, 0m, 0m);
                continue;
            }

            if (lines[i].Kind == LineKind.Note)
            {
                result[i] = new ComputedLine(lines[i], level[i], false, 0m, 0m, 0m);
                continue;
            }

            var isSummary = i + 1 < lines.Count && level[i + 1] > level[i];
            if (!isSummary)
            {
                result[i] = new ComputedLine(lines[i], level[i], false, lines[i].Total, lines[i].Quantity, lines[i].UnitPrice);
                if (level[i] == 0)
                    runningMain += lines[i].Total;
                continue;
            }

            var computedSummary = RollUp(lines, level, i, result, consumed, out _);
            if (level[i] == 0)
                runningMain += computedSummary.Total;
        }

        return result;
    }

    /// <summary>Sets IsSummary/IsQty*/IsRateVisible/ComputedTotal, the display values, the normalized level and the zebra
    /// shade, for live editing. Raw quantity and unit price are never touched: the summary's rate is its
    /// own unit price and children own their quantity. Every other top-level unit is shaded; a summary's
    /// children share its shade so the group reads as one block.</summary>
    public static void Apply(IReadOnlyList<InvoiceLine> lines)
    {
        var unit = 0;
        foreach (var computed in Compute(lines))
        {
            var line = computed.Line;
            if (computed.Level == 0)
                unit++;
            if (line.Level != computed.Level)
                line.Level = computed.Level;
            line.IsSummary = computed.IsSummary;
            line.IsShaded = unit % 2 == 0;
            line.IsQtyEditable = line.Kind == LineKind.Normal && !computed.IsSummary;
            line.IsQtyDisplay = line.Kind == LineKind.Normal && computed.IsSummary;
            line.IsRateVisible = line.Kind == LineKind.Normal && computed.Level == 0;
            line.IsSubtotal = line.Kind == LineKind.Subtotal;
            line.IsTotalVisible = line.Kind == LineKind.Normal && computed.Level == 0;
            line.ComputedTotal = computed.IsSummary || line.Kind == LineKind.Subtotal ? computed.Total : null;
            line.DisplayQuantity = computed.Quantity;
            line.DisplayUnitPrice = computed.UnitPrice;
        }
    }

    /// <summary>A line can never be deeper than one below the line above it; the first line is always main.</summary>
    private static int[] EffectiveLevels(IReadOnlyList<InvoiceLine> lines)
    {
        var level = new int[lines.Count];
        for (var i = 0; i < lines.Count; i++)
            level[i] = i == 0 ? 0 : Math.Min(lines[i].Level, level[i - 1] + 1);
        return level;
    }

    private static ComputedLine RollUp(IReadOnlyList<InvoiceLine> lines, int[] level, int index, ComputedLine[] result, bool[] consumed, out int next)
    {
        var summary = lines[index];
        // The summary owns the rate: total = children's quantity × its unit price.
        // Its own quantity never counts once it has children — children own the quantity.
        decimal quantity = 0m;
        var i = index + 1;
        while (i < lines.Count && level[i] > level[index])
        {
            var childIndex = i;
            ComputedLine child;
            if (lines[i].Kind == LineKind.Normal && i + 1 < lines.Count && level[i + 1] > level[i])
            {
                child = RollUp(lines, level, i, result, consumed, out var after);
                i = after;
            }
            else
            {
                // shortcut: notes and subtotals nested in a group show no amounts — the summary owns all pricing.
                child = lines[i].Kind == LineKind.Normal
                    ? new ComputedLine(lines[i], level[i], false, lines[i].Total, lines[i].Quantity, lines[i].UnitPrice)
                    : new ComputedLine(lines[i], level[i], false, 0m, 0m, 0m);
                i++;
            }

            result[childIndex] = child;
            consumed[childIndex] = true;
            if (lines[childIndex].Kind == LineKind.Normal)
                quantity += child.Quantity;
        }

        var computedSummary = new ComputedLine(summary, level[index], true, quantity * summary.UnitPrice, quantity, summary.UnitPrice);
        result[index] = computedSummary;
        next = i;
        return computedSummary;
    }
}
