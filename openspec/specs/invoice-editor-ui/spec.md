# invoice-editor-ui Specification

## Purpose

Defines how the invoice editing screen is operated: how the import actions are accessed, how new line items (line, note, subtotal) are added below the lines grid, and how line actions are labeled with icons.

## Requirements

### Requirement: Consolidated import menu
The invoice screen SHALL offer the three import actions — import spreadsheet, paste lines, pull from solidtime — through a single dropdown menu button placed on the right side of the "Lines" header row. The screen SHALL NOT show these three actions as separate buttons.

#### Scenario: Menu contents
- **WHEN** the user opens the import menu on a draft invoice
- **THEN** the menu offers import spreadsheet, paste lines, and pull from solidtime as its three actions

#### Scenario: Action behaves as before
- **WHEN** the user picks an action from the menu
- **THEN** the same flow runs as the former button: file picker and mapping dialog for spreadsheet import, clipboard paste flow for paste, solidtime picker dialog for pull from solidtime

#### Scenario: Menu unavailable outside drafts
- **WHEN** the selected invoice is finalized or paid
- **THEN** the import menu is disabled and no import action can be started

### Requirement: Click-to-add area below the lines
The invoice screen SHALL show, below all line rows, a shaded rounded-rectangle area with a dotted border spanning the width of the lines. Clicking the area SHALL add a new normal line, equivalent to the former "Add Line" action.

#### Scenario: Click adds a line
- **WHEN** the user clicks the add area on a draft invoice
- **THEN** a new normal line is appended to the lines and the totals recompute

#### Scenario: Area inert outside drafts
- **WHEN** the user clicks the add area while the selected invoice is finalized
- **THEN** no line is added

### Requirement: Hover sections for line types
When the pointer hovers over the add area, it SHALL split into three separately bordered rounded-rectangle sections — new line, new note, subtotal — each identified by an SVG icon instead of a text label. Clicking a section SHALL add the matching line type.

#### Scenario: Hover reveals the sections
- **WHEN** the pointer enters the add area
- **THEN** three icon-marked sections (new line, new note, subtotal) are shown in place of the single add target

#### Scenario: Section adds its type
- **WHEN** the user clicks the note section
- **THEN** a note line is appended; clicking the subtotal section appends a subtotal line; clicking the line section appends a normal line

#### Scenario: Icons, not labels
- **WHEN** the hover sections are shown
- **THEN** each section displays only its SVG icon, with no text label

### Requirement: New invoice bar at the top of the list
The invoice screen SHALL show a full-width shaded rounded-rectangle bar labeled "New Invoice" at the top of the invoice list, above the first list entry, instead of a system-style button. Clicking the bar SHALL start a new invoice draft, equivalent to the former "New Invoice" button.

#### Scenario: Bar starts a draft
- **WHEN** the user clicks the "New Invoice" bar at the top of the invoice list
- **THEN** a new draft invoice is started, exactly as the former "New Invoice" button did

#### Scenario: Bar placement and style
- **WHEN** the invoice screen is displayed
- **THEN** the "New Invoice" bar spans the full width of the invoice list column, is shaded with rounded corners, and sits above the first list entry

### Requirement: Invoice date picker
The invoice screen SHALL offer the invoice date through a date picker control instead of a free-text field, displaying the selected date as YYYY-MM-DD. The picker SHALL default to today for a new draft and SHALL show the stored date when an existing draft is selected.

#### Scenario: New draft defaults to today
- **WHEN** a new invoice draft is started
- **THEN** the date picker shows today's date

#### Scenario: Existing draft shows its stored date
- **WHEN** an existing draft invoice is selected in the list
- **THEN** the date picker shows that draft's stored invoice date

#### Scenario: Saving uses the picked date
- **WHEN** a draft is saved with a date picked from the date picker
- **THEN** the invoice is stored with that date and no date-parse error is possible

### Requirement: Customer dropdown width is bounded
The invoice screen's customer dropdown SHALL size to the selected customer's name within a bounded width: a minimum width keeps short names usable, and a maximum width (480 px) ensures the dropdown cannot grow into the adjacent invoice date and number fields.

#### Scenario: Long customer names stay within the cap
- **WHEN** the invoice screen displays a customer with a very long name
- **THEN** the dropdown grows toward but never past its maximum width, leaving the date and number fields in place

#### Scenario: Short name keeps the minimum width
- **WHEN** the selected customer has a short name
- **THEN** the dropdown holds its minimum width instead of shrinking to the text

### Requirement: Reorder gripper on each line
The invoice screen SHALL show a gripper handle at the left edge of every line row. Pressing the gripper and dragging SHALL pick the line up for reordering; the drag SHALL be available only while the selected invoice is a draft.

#### Scenario: Gripper visible on every line
- **WHEN** a draft invoice with normal, note, subtotal and summary lines is displayed
- **THEN** every line row shows a gripper handle on its left edge

#### Scenario: No dragging outside drafts
- **WHEN** the selected invoice is finalized or paid
- **THEN** dragging a line's gripper does not start a reorder drag

### Requirement: Drop indicator with level preview
While a line drag is in progress, the editor SHALL show a colored indicator line at the position where the line would be dropped. The indicator SHALL be indented to child depth when the drop position is directly below a summary line, and unindented (main depth) otherwise, so the user can see whether the line will be included in that summary.

#### Scenario: Indicator follows the pointer
- **WHEN** a line is being dragged and the pointer moves between line rows
- **THEN** a colored indicator line is shown at the insertion point nearest the pointer

#### Scenario: Indicator indents below a summary
- **WHEN** the indicator sits directly below a summary line
- **THEN** the indicator is indented to the summary's child depth

#### Scenario: Indicator unindented elsewhere
- **WHEN** the indicator sits below a non-summary line or at the top of the list
- **THEN** the indicator is shown at main depth

### Requirement: Drop places the line at the indicated position and level
Dropping a dragged line SHALL move it to the indicator's position and set its outline level to the level the indicator showed: child of the summary above when indented below it, otherwise the same level as the line above the drop point (top-level when dropped at the top). Summary roll-ups, running subtotals and invoice totals SHALL recalculate after the drop.

#### Scenario: Summary line moved above its details
- **WHEN** the user drags a summary line and drops it above the lines it should group
- **THEN** the summary line appears at that position and the invoice totals are unchanged

#### Scenario: Line dropped under a summary joins it
- **WHEN** the user drops a line directly below a summary line, where the indicator was indented
- **THEN** the line becomes a child of that summary and the summary's rolled-up quantity and total include the line

#### Scenario: Line dropped elsewhere keeps sibling level
- **WHEN** the user drops a line between two child lines of a group
- **THEN** the line becomes a sibling child of the same group

#### Scenario: Line dropped at the top becomes top-level
- **WHEN** the user drops a line above the first line in the list
- **THEN** the line is placed first and becomes a top-level line

#### Scenario: Drop on a non-draft does nothing
- **WHEN** a drop is performed while the selected invoice is finalized
- **THEN** the line order is unchanged

### Requirement: Group moves with a dragged summary
Dragging a summary line SHALL move the summary together with all of its child lines, preserving their relative order and levels, so the group and its rolled-up total stay intact. Dropping the group SHALL recalculate summaries and totals from the new order.

#### Scenario: Summary carries its children
- **WHEN** the user drags a summary line that has child lines and drops it elsewhere
- **THEN** the summary and all of its children appear at the drop position, in their original relative order

#### Scenario: Group total preserved after the move
- **WHEN** a summary group is dragged to the top of the list
- **THEN** the summary's rolled-up total and the invoice totals are the same as before the drag

### Requirement: Draft invoice number field with suggestion
The invoice screen SHALL offer an invoice number field in the draft header area, editable only while the selected invoice is a draft.

#### Scenario: Field disabled on non-drafts
- **WHEN** a finalized or paid invoice is selected
- **THEN** the number field is disabled

#### Scenario: Stored number fills the field
- **WHEN** a draft stored with number "2026-042" is selected
- **THEN** the field shows "2026-042" and no watermark

### Requirement: Number field watermark and padding
When the number field is empty, it SHALL display, as watermark text, the digits finalization would generate next (e.g. 00042, no `Invoice` prefix). Entering a value SHALL replace the watermark, and the watermark SHALL never be submitted as the number. A value entered in the field SHALL be left-padded to five digits on save, and finalization SHALL store the field's value left-padded to five digits as bare digits — the `Invoice` prefix is display-only.

#### Scenario: Watermark suggests the next number
- **WHEN** a draft with no stored number is selected and the settings counter is at 42
- **THEN** the empty number field shows 00042 as watermark text

#### Scenario: Entered digits are padded on save
- **WHEN** the user enters "42" in the number field and saves the draft
- **THEN** the field and the stored draft number show "00042"

### Requirement: Persistent invoice history note
The invoice screen SHALL show, directly above the bottom action buttons, a boxed note listing the selected invoice's numbering history whenever that invoice has history: each retired number with its retirement date and the solidtime tags left on the time entries. The note SHALL remain visible across reloads and selections, independent of transient status messages, and SHALL NOT be shown for invoices without history.

#### Scenario: Note appears after reopening
- **WHEN** a finalized invoice is reopened and confirmed
- **THEN** a boxed note above the action buttons lists the retired number, its retirement date, and the tags left on solidtime entries

#### Scenario: Note persists across reloads
- **WHEN** the app reloads and the reopened invoice is selected
- **THEN** the history note is still shown

#### Scenario: No note without history
- **WHEN** an invoice that has never been reopened is selected
- **THEN** no history note is shown

#### Scenario: Multiple retirements are listed
- **WHEN** an invoice with two retired numbers is selected
- **THEN** the note lists both retired numbers with their dates and tags
