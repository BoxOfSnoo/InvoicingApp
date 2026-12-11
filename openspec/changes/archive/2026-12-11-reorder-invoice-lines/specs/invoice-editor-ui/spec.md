# Spec Delta

## ADDED Requirements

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
