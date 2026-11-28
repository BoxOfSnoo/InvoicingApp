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
