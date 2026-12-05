# Design

## Context

See proposal.md — Why. Current state: `InvoiceListView.axaml` shows three import buttons on the "Lines" row (`OnImportSpreadsheet`, `OnPasteLines`, `OnPullSolidtime` in code-behind) and three text buttons ("Add Line / Add Note / Add Subtotal") below the lines `ItemsControl`, bound to `AddLineCommand`, `AddNoteCommand`, `AddSubtotalCommand`. `OnPasteLines` reads clipboard text, runs `PasteLinesCommand`, and opens `PasteMappingDialog` when `PendingPaste` is set. Avalonia 12.2, Fluent theme. The app already renders SVG-style icons via `GeometryStringConverter` + `Path` (nav icons in `MainWindow.axaml`); `GeometryStringConverter` is registered as a window resource in `MainWindow.axaml`.

## Goals / Non-Goals

**Goals:**
- One dropdown for the three import actions; Ctrl+V/Cmd+V triggers the same paste flow; a shaded dotted add-area below the lines that splits into three icon-only sections on hover.
- Keep all VM behavior untouched — every action reuses existing commands/handlers.

**Non-Goals:**
- The bottom action row (Save/Finalize/Mark Paid/Reopen/Delete/Export) and other screens stay as-is.
- No new NuGet dependencies; no changes to `InvoicingApp.Core` commands.

## Decisions

1. **Import dropdown = `DropDownButton` + `MenuFlyout`/`MenuFlyoutItem`s** placed right-aligned in the "Lines" row (`HorizontalAlignment="End"` via the row's grid/StackPanel rework). The three `MenuFlyoutItem` Click handlers call the existing code-behind methods unchanged. Alternative considered: `ComboBox`/`Menu` in a `MenuBar` — heavier and doesn't fit a single in-row action.
2. **Keyboard paste = `KeyBinding` on the `InvoiceListView` root** with `KeyGesture { Key=V, Modifiers=Control }`. Avalonia's `KeyMap` converts Control gestures to Command on macOS, so one binding covers both platforms; if macOS verification shows Cmd not firing, add a `Meta` variant binding. The handler calls a new `PasteFromClipboardAsync()` — the extracted body of `OnPasteLines` — so menu item and shortcut share one path. The handler first checks the focused element: if it is (or contains) a `TextBoxBase`, the gesture is ignored so text fields keep their native paste. Alternative: `KeyDown` handler with manual modifier checks — more code, same result.
3. **Add area = two stacked panels toggled by `IsPointerOver`** on a wrapping `Border`:
   - Default: one shaded rounded-rectangle target (light background, `CornerRadius`), clickable → `AddLineCommand`.
   - Hover: a row of three bordered rounded-rectangle icon buttons (line / note / subtotal) → `AddLineCommand` / `AddNoteCommand` / `AddSubtotalCommand`.
   - Avalonia `Border` has no dash support, so the dotted outline is an overlaid `Rectangle` (`StrokeDashArray`, `RadiusX/RadiusY`) inside the shaded `Border`.
   - The hover state also activates when any section button has keyboard focus, so note/subtotal stay reachable without a mouse.
4. **Icons = three SVG path-data strings** rendered with the existing `GeometryStringConverter` + `Path` pattern (plus-sign for line, note/comment glyph for note, Σ-like sum glyph for subtotal), defined as view resources in `InvoiceListView.axaml`. They stay in the view layer, not Core: nav icons live in `MainWindowViewModel` only because they are data-driven list items.

## Risks / Trade-offs

- [Avalonia `Border` cannot draw dashed borders] → overlay `Rectangle` with `StrokeDashArray`; verify corner rendering matches the shaded fill.
- [Cmd+V gesture mapping on macOS is version-dependent] → verify on a Mac during apply; fallback is an extra `Meta` binding (small, isolated).
- [Hover-only reveal hides note/subtotal from pointer-free users] → focus also triggers the hover state; default strip still adds a line by click/Enter.
- [Gesture fires while a dialog is open] → `PasteMappingDialog`/import dialogs are modal windows; focus stays outside `InvoiceListView`, so the view-level binding does not run.

## Migration Plan

None — UI-only change; no data or persistence impact. Rollback = revert the XAML/code-behind edits.
