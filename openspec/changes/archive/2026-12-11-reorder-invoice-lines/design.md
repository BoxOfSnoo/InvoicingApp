# Design

## Context

The editor's line list lives in `InvoiceListViewModel.Lines` (ObservableCollection) rendered by `InvoiceListView.axaml` via ItemsControl; row flags (`IsShaded`, `IsQtyEditable`…) are mutated by VM/hierarchy and bound in the row template — the established pattern for editor state. `InvoiceLineHierarchy.Apply` normalizes levels (never deeper than one below the line above) and recomputes summaries; `RecomputeTotals` re-syncs draft.Lines. All line commands are gated `if (!IsDraft) return`.

## Goals / Non-Goals

**Goals:**
- Drag-to-reorder via a gripper, with a drop indicator that previews both position and resulting outline level.
- One rule that decides the resulting level, shared by preview and drop so the indicator never lies.
- Group-coherent moves for summary lines.
- Pure-VM move logic that unit tests can cover without Avalonia.

**Non-Goals:**
- Up/down buttons (user chose drag-only).
- Auto-scroll of the lines ScrollViewer during drag (invoice line lists are short).
- Cross-invoice or cross-control drag and drop; no OS clipboard/data-object drag.

## Decisions

**1. Pointer-capture drag on the gripper, not `DragDrop.DoDragDrop`.**
Gripper `PointerPressed` captures the pointer; `PointerMoved`/`PointerReleased` on the gripper drive the whole drag. The pointer's Y is translated into the ItemsControl's panel coordinates to find the insertion row; release computes the final index and calls the VM. Alternative: Avalonia's built-in DnD (`DoDragDrop` + drop handlers) — rejected: heavier plumbing (DataObject, per-target handlers) for an intra-list reorder, and continuous indicator updates are awkward through its event model. A ~4px movement threshold before entering drag state avoids accidental drags; below threshold the press does nothing.

**2. View supplies only an insertion index; VM owns level semantics.**
`PreviewDrop(int index)` (drag-over) and `MoveLine(InvoiceLine dragged, int index)` (release) both compute the resulting level with the same single rule: **the level of the line below the insertion point; for append-at-end, the level of the last line.** Directly below a summary, the line below is its child, so the rule yields child level — exactly the "indented = included in summary" case. Normalization in `InvoiceLineHierarchy` remains the safety net.

**3. Drop indicator as per-row flags, following the house pattern.**
`InvoiceLine` gains two editor flags: `IsDropBefore` (show the indicator at this row's top edge) and `DropPreviewIndent` (the indicator's left margin). `PreviewDrop` clears the flags on all lines and sets them on the line below the insertion point. The row template binds a 2-3 px colored Border (accent `#1976D2`) to them. No overlay canvas, no code-behind positioning.

**4. Group move = remove block, set level, reinsert.**
`MoveLine` slices the dragged line plus its contiguous deeper-level block out of `Lines`, sets the dragged line's level to the rule's level, keeps children at their relative depths, and reinserts the block at the target index. Then `RecomputeTotals()` — same call every other line command makes, which re-applies the hierarchy and syncs draft.Lines. Dropping a group directly below another summary makes the whole block children of that summary; children keep relative depth under the new parent.

**5. Gripper placement.**
New narrow leftmost grid column in the row template (existing columns shift right), holding a dots (⋮⋮) icon with `SizeAll`-style cursor, visible on every line row. Draft gating is enforced in the VM commands, not by hiding the gripper — rows stay visually identical for finalized invoices, matching how remove/demote buttons already just fail silently outside drafts.

## Risks / Trade-offs

- [Pointer-captured moves route to the gripper, so row hover states elsewhere don't fight the drag] → nothing to mitigate; capture is released on pointer-up.
- [No auto-scroll] → dragging beyond the visible edge requires scroll-wheel first; acceptable for typical invoice length.
- [Dropping between a summary and a main line is impossible — the rule always yields child level there] → drop after the group's last child instead; predictable trade-off of one simple rule.
- [Indicator flags must not leak after a cancelled drag] → `PreviewDrop` clears all flags each call and pointer-release clears them once more before moving.

## Migration Plan

None: `Level` is already persisted per line; reorder only changes order and levels through existing storage on save. Rollback = revert commit; no schema or data migration.
