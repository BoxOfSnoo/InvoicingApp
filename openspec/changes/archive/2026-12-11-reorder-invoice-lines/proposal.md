# Proposal

## Why

Invoice lines can be added, removed, demoted and promoted, but their order is fixed at entry order. To present a summary before the lines it groups, the user must add the summary at the bottom and has no way to move it up. Reordering by drag is the natural gesture for a line list.

## What Changes

- Each invoice line row gains a gripper handle on its left edge; dragging it moves the line.
- While dragging, a colored drop indicator shows where the line will land; when that spot is directly below a summary line, the indicator is indented to the summary's child level, showing the line will be included in that summary's roll-up.
- Dropping reorders the line and, when dropped as a child, sets its level; summary roll-ups and invoice totals recalculate.
- Dragging a summary line moves its whole group (the summary plus its children) so the group and its total stay intact.
- Reordering is available on drafts only; finalized/paid invoices remain immutable, matching every other line action.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `invoice-editor-ui`: adds requirements for the reorder-by-drag interaction: gripper affordance, drop indicator with indentation preview, drop-level semantics, group moves, and draft-only availability.

## Impact

- `src/InvoicingApp.Core/ViewModels/InvoiceListViewModel.cs`: new move command (single line or whole group, with target level).
- `src/InvoicingApp.Core/InvoiceLineHierarchy.cs`: no semantic change expected — existing normalization already re-levels orphans; verified during implementation.
- `src/InvoicingApp/Views/InvoiceListView.axaml` + `.axaml.cs`: gripper column, pointer-drag handling, drop indicator rendering.
- Tests: ViewModel move-command tests (order, level, group, draft-only, totals recalculation).
