# invoice-import Specification

## Purpose

Turns job-information spreadsheets into invoice detail lines on a draft invoice.

## Requirements

### Requirement: Import spreadsheet into draft invoice
The system SHALL allow importing an .xlsx or .csv file into a draft invoice, mapping spreadsheet columns to line fields (description required; quantity and unit price), with suggested mappings inferred from column headers.

#### Scenario: Import with header inference
- **WHEN** the user imports a sheet whose headers are "Task", "Hours", "Rate"
- **THEN** the system suggests mapping Task to description, Hours to quantity, Rate to unit price, and the user can adjust before importing

### Requirement: Invalid rows are reported, not silently dropped
The system SHALL validate each row (non-empty description, numeric quantity and unit price where mapped) and SHALL show the user a list of rejected rows with reasons before completing the import.

#### Scenario: Partially invalid sheet
- **WHEN** the user imports a sheet where row 4 has a non-numeric quantity
- **THEN** valid rows import as lines and row 4 is reported with its reason and not imported

### Requirement: Import only into drafts
The system SHALL restrict spreadsheet import to draft invoices.

#### Scenario: Import into finalized invoice
- **WHEN** the user attempts to import into a finalized invoice
- **THEN** the import is refused with an explanatory message

### Requirement: Paste spreadsheet cells into draft invoice
The system SHALL allow pasting tab-separated clipboard text (cells copied from a spreadsheet) into a draft invoice as new detail lines. Columns SHALL be positional and headerless: date, reference number, description, and an optional amount; each row SHALL populate the line's date (parsed as an actual date), reference, and description fields, with quantity 1 and the pasted amount as unit price (0 when absent).

#### Scenario: Paste rows without amounts
- **WHEN** the user pastes "Oct 30 2026⇥4084⇥Swiss Connection" followed by similar rows, with no amount column
- **THEN** a line is added with date October 30 2026, reference "4084", description "Swiss Connection", quantity 1, and unit price 0

#### Scenario: Paste rows with amounts
- **WHEN** the user pastes "Oct 27 2026⇥4083⇥Master Clockmakers⇥12.00"
- **THEN** a line is added with date October 27 2026, reference "4083", description "Master Clockmakers", quantity 1, and unit price 12.00

#### Scenario: Rows with quoted or empty cells
- **WHEN** a pasted row contains a cell with embedded line breaks (quoted on the clipboard) or trailing spaces
- **THEN** the cell content is preserved (whitespace trimmed at the edges) and the row imports as one line

### Requirement: Column mapping picker for unexpected layouts
The system SHALL present a column-mapping picker when pasted data has more than four columns or when the positional parse fails (the date column does not parse as a date, or the amount column is not numeric, ignoring currency symbols). The chosen mapping SHALL NOT be persisted between pastes.

#### Scenario: Extra columns open the picker
- **WHEN** the user pastes a block with six columns (date, reference, customer, description, amount, notes)
- **THEN** the picker opens with an initial guess of date=1, reference=2, description=4, amount=5, and confirming adds lines built from the chosen columns only

#### Scenario: Format failure opens the picker
- **WHEN** the user pastes "Ref 12⇥Oct 30 2026⇥Swiss Connection⇥166.06" (columns shifted so the positional date column is not a date)
- **THEN** the picker opens; with date=2, reference=1, amount=4 chosen, confirming adds the line with date October 30 2026, reference "Ref 12", description "Swiss Connection", unit price 166.06

#### Scenario: Mapping is not remembered
- **WHEN** a wide paste is confirmed and another wide paste is made later
- **THEN** the picker opens again with the initial guess, not the previously chosen mapping

### Requirement: Picker shows example row and parse preview
The picker SHALL offer each field (date, reference, description, amount) a choice of pasted column or none, SHALL display an example row from the pasted data with its cell contents, and SHALL preview how that row parses under the current choices.

#### Scenario: Preview updates with choices
- **WHEN** the picker is open and the user changes a field's column choice
- **THEN** the example row's shown cells stay fixed and the parse preview updates to reflect the new choice

### Requirement: Unparseable paste content is reported
The system SHALL skip pasted rows whose description column is empty and SHALL report how many rows were added and skipped. Under the confirmed mapping, a date cell that cannot be parsed SHALL leave the line's date empty and keep the raw text in the description rather than dropping the row.

#### Scenario: Partially empty paste
- **WHEN** the user pastes 5 rows of which 2 have an empty description
- **THEN** 3 lines are added and the status message reports 3 added and 2 skipped

#### Scenario: Unrecognized date format
- **WHEN** the user pastes "Q3 batch⇥4084⇥Swiss Connection" and confirms the default mapping in the picker
- **THEN** the line is added with an empty date and description "Q3 batch – 4084 Swiss Connection"

### Requirement: Paste only into drafts
The system SHALL restrict clipboard paste to draft invoices.

#### Scenario: Paste into finalized invoice
- **WHEN** the user attempts to paste into a finalized invoice
- **THEN** no lines are added and the user is told pasting requires a draft

### Requirement: Keyboard paste shortcut
The system SHALL start the clipboard paste flow when the user presses Ctrl+V (Cmd+V on macOS) while the invoice screen is focused, performing the same steps as picking paste lines from the import menu, including the column-mapping picker for unexpected layouts. The shortcut SHALL be restricted to draft invoices, like paste in general.

#### Scenario: Ctrl+V pastes clipboard rows
- **WHEN** the user presses Ctrl+V on Windows or Linux while the invoice screen is focused outside a text field and the clipboard holds tab-separated rows
- **THEN** the same lines are added as a menu paste, or the mapping picker opens for unexpected layouts

#### Scenario: Cmd+V on macOS
- **WHEN** the user presses Cmd+V on macOS under the same conditions
- **THEN** the same paste happens

#### Scenario: Text fields keep their own paste
- **WHEN** the user presses Ctrl+V while a text field on the invoice screen, such as a line description, has focus
- **THEN** the clipboard is pasted into that field and no invoice lines are added

#### Scenario: Shortcut on a finalized invoice
- **WHEN** the user presses the shortcut while a finalized invoice is selected
- **THEN** no lines are added and the user is told pasting requires a draft
