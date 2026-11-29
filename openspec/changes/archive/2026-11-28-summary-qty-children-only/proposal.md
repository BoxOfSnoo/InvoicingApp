# Proposal

## Why

When a line that already holds a quantity gains a child line, the summary keeps its own quantity as an additive input, so the group's total becomes (parent qty + child qty) x rate — double-counting the parent's amount the moment the user expects the child to own the quantity. A summary line should reflect only what is underneath it.

## What Changes

- A summary line's total SHALL be computed from its children's quantities only (times the summary's unit price as the rate); the summary's own quantity no longer adds once children exist.
- When a line gains its first child by demotion and the child has no quantity, the parent's quantity SHALL be copied onto the child and the parent's quantity zeroed, so the visible amount does not change at the moment of demotion and the child becomes the quantity owner.
- Demoting a line that already holds a quantity under a parent that also holds one keeps the child's quantity as-is; the parent's quantity no longer contributes.
- **BREAKING**: invoices stored with a summary line whose own quantity was meant to add to its children's will recompute with a smaller total on regeneration, since that quantity is now ignored.

## Capabilities

### New Capabilities

- none

### Modified Capabilities

- `invoice-management`: the "Edit detail lines" requirement gains the summary roll-up semantics — summary totals come from children only, with the demote-time quantity transfer.

## Impact

- `src/InvoicingApp.Core/InvoiceLineHierarchy.cs` — `RollUp` no longer seeds quantity with the summary's own; `Apply` doc comment update.
- `src/InvoicingApp.Core/ViewModels/InvoiceListViewModel.cs` — `DemoteLine` transfers quantity to an empty first child and zeroes the parent.
- `tests/InvoicingApp.Tests/InvoiceTotalsCalculatorTests.cs` — summary-with-own-qty expectations change.
- `tests/InvoicingApp.Tests/InvoiceExcelReportTests.cs` — the "own qty plus children (1 + 2 + 3 = 6)" export case becomes children-only (2 + 3 = 5).
- `tests/InvoicingApp.Tests/InvoiceListViewModelTests.cs` — demote transfer scenarios.
- Solidtime integration unaffected: its summary lines already carry quantity 0 with children owning the hours.
