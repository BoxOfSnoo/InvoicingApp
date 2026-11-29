# Design

## Context

`InvoiceLineHierarchy.RollUp` seeds the rolled-up quantity with `summary.Quantity`, so a line holding a quantity contributes it forever, even after children arrive. `DemoteLine` mutates only `Level`. The UI already treats a summary's quantity as display-only (`IsQtyDisplay`), and Solidtime projections already produce summaries with quantity 0 and children carrying hours.

## Goals / Non-Goals

**Goals:**
- Summary totals reflect children only.
- Demoting an empty line under a quantity-holding parent transfers the quantity visibly (no amount jump).

**Non-Goals:**
- No schema/migration change: quantity stays a column on every line; a summary's quantity is simply 0 once transferred.
- No change to Solidtime projection, notes, subtotals, or promotion behavior.
- No backfill of stored invoices: regeneration recomputes from the new rule (see Risks).

## Decisions

**1. Compute-time rule in `RollUp`, not demote-time-only.**
Start the roll-up sum at 0 instead of `summary.Quantity`. Alternative: keep the additive rule and only transfer at demote — rejected because stored invoices and any other path that produces a summary with a stale quantity (import, Solidtime edits) would still double-count. The compute rule makes "summary = children" hold everywhere, and the demote transfer becomes a UX convenience rather than a correctness mechanism.

**2. Transfer in `DemoteLine`, guarded to the empty-first-child case.**
When the demoted line's quantity is 0 and the parent has quantity > 0, copy the parent's quantity to the child and set the parent's to 0. Only then — otherwise a demoted line with its own quantity keeps it, and the parent's quantity stops counting by rule 1. Alternatives: summing parent into child (the double-count the user rejected), or prompting (no dialog for a one-way arithmetic choice).

**3. Zero the parent rather than leaving the stale quantity.**
Even though `RollUp` ignores it after rule 1, a nonzero orphaned quantity would resurface if all children are promoted away, and it misrepresents stored data. Zeroing keeps the line's data honest.

## Risks / Trade-offs

- [Stored invoices with a summary quantity meant to add will recompute smaller on regeneration] → Accepted as the BREAKING change in the proposal; drafts recompute live anyway.
- [Summary whose children are all notes/subtotals now totals 0 instead of qty x rate] → Correct per the new rule; such a group had no billable children, so 0 is the honest total.
- [Transfer only fires on an empty child, so a parent's quantity is silently dropped when a quantity-holding line is demoted under it] → This is the spec'd scenario ("Demoting a line that already has quantity"); undo (promote, re-add) is available.
