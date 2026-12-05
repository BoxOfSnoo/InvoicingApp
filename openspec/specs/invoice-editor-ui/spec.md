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
