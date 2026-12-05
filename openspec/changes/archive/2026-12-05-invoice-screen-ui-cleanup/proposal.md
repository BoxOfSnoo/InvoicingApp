# Proposal

## Why

The Invoice screen presents seven visible buttons in two crowded rows (three import methods on the "Lines" row, three add-line-type buttons below the lines grid), which is confusing and invites mis-clicks. Importing is also mouse-only: there is no keyboard path for the most common data-entry action, pasting spreadsheet rows.

## What Changes

- Collapse the three import buttons on the "Lines" row (Import Spreadsheet, Paste Lines, Pull from solidtime) into a single dropdown button placed on the right side of the row.
- Make pasting keyboard-accessible: Ctrl+V (Cmd+V on macOS) triggers the same paste flow as the Paste Lines menu item, including the column-mapping picker when needed.
- Replace the "Add Line / Add Note / Add Subtotal" text buttons below the lines grid with a click-to-add area at the bottom of all rows: a shaded, dotted-border rounded rectangle that adds a new line when clicked. On hover it splits into three bordered rounded-rectangle sections — new line, new note, subtotal — each marked with a clear SVG icon instead of a text label.
- Remove the three old text buttons.

Assumption (user said "perhaps"): the three hover sections replace the single click-to-add area while hovered; the default (non-hover) state is the single dotted add strip that adds a plain line on click.

## Capabilities

### New Capabilities
- `invoice-editor-ui`: Interaction model of the invoice editing screen — consolidated import menu, click-to-add / hover add zone for line types, icon-only line actions, and the keyboard paste shortcut wiring.

### Modified Capabilities
- `invoice-import`: Paste gains a keyboard trigger (Ctrl+V / Cmd+V) in addition to the menu item; paste behavior itself is unchanged.

## Impact

- `src/InvoicingApp/Views/InvoiceListView.axaml` and `InvoiceListView.axaml.cs`: dropdown button, key handling, add-zone controls; the paste flow is refactored into one method shared by the menu item and the shortcut.
- `src/InvoicingApp.Core`: no command changes required — `AddLineCommand`, `AddNoteCommand`, `AddSubtotalCommand`, and `PasteLinesCommand` already exist; icon path-data strings may live beside the existing nav icons in `MainWindowViewModel` if shared.
- Reuses the existing SVG pattern (`GeometryStringConverter` + `Path`, already used for nav icons); no new dependencies.
- Tests: existing `InvoiceListViewModelTests` and `ClipboardPasteTests` must keep passing (VM behavior unchanged); hover/dropdown interactions are view-level and verified manually.
