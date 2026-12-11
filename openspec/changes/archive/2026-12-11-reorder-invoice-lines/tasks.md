# Tasks

## 1. ViewModel move logic

- [x] 1.1 Add `IsDropBefore` and `DropPreviewIndent` editor flags to `InvoiceLine` (Models.cs), raising change notifications like the existing flags; verify `InvoiceLineTests` still pass
- [x] 1.2 Implement the level rule helper (level of line below insertion point; last line's level at end) plus `PreviewDrop(int index)` in `InvoiceListViewModel`, clearing flags on all lines then setting them on the target line; verify a new test: preview below a summary indents to child depth
- [x] 1.3 Implement `MoveLine(InvoiceLine line, int index)`: draft gate, slice dragged line (+ its contiguous deeper-level block when it is a summary), set dragged level by the rule, keep children at relative depths, reinsert, then `RecomputeTotals()`; verify new ViewModel tests for each spec scenario (summary moved to top, drop under summary joins it, drop between siblings stays sibling, drop at top becomes level 0, group moves intact with total preserved, no-op outside drafts)

## 2. Editor UI

- [x] 2.1 Add the leftmost gripper column to the row template in `InvoiceListView.axaml` (dots icon, drag cursor), shifting existing columns; verify app runs and every row kind (normal, note, subtotal, summary, child) shows the gripper
- [x] 2.2 Add the drop indicator Border to the row template bound to `IsDropBefore`/`DropPreviewIndent`; verify it appears only during preview drags in manual testing
- [x] 2.3 Implement gripper pointer handling in `InvoiceListView.axaml.cs`: press-capture with ~4 px threshold, move → translate pointer Y into the lines panel → compute insertion index → `PreviewDrop`, release → `MoveLine` + clear flags; verify a manual drag reorders lines and a summary group moves together (spec scenarios)

## 3. Integration check

- [x] 3.1 Run `dotnet test`, publish Debug (`dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64`), launch `builds/Debug/InvoicingApp.exe` and walk the spec scenarios end-to-end: reorder, indent preview under summary, recalculation of totals, no drag on finalized invoice
