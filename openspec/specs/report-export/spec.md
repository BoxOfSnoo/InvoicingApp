# report-export Specification

## Purpose

Summary reports over stored invoices (invoice listing, taxes collected) with on-screen preview and PDF/Excel/CSV export, extensible by adding one class per report.

## Requirements

### Requirement: Reports page lists available reports
The system SHALL show a Reports page where the user selects from the available reports, and each report appears by its own title.

#### Scenario: Open Reports page
- **WHEN** the user opens the Reports page
- **THEN** every registered report is listed and selectable by title

### Requirement: Report preview
The system SHALL show the selected report's rows on screen before export, recomputed when the user changes the report or its filters.

#### Scenario: Preview a report
- **WHEN** the user selects a report
- **THEN** the report's rows are displayed on screen

#### Scenario: Empty result
- **WHEN** the selected report and filters match no invoices
- **THEN** the preview shows no rows and export still produces a valid file with headers and zero data rows

### Requirement: Invoice listing report
The system SHALL provide an invoice listing report showing one row per invoice with number, date, customer, status, and invoice total, and SHALL support optional filters: a specific customer, a year, and an invoice status.

#### Scenario: All invoices
- **WHEN** the user runs the invoice listing with no filters
- **THEN** every stored invoice appears as one row

#### Scenario: Filtered to one customer and year
- **WHEN** the user selects a customer and a year
- **THEN** only that customer's invoices dated in that year appear, ordered by invoice date

### Requirement: Taxes collected report
The system SHALL provide a taxes collected report showing one row per invoice with each applied tax's label and amount taken from the invoice's tax snapshot, plus a totals line summing each tax column, and SHALL support optional filters: a specific customer and a year.

#### Scenario: Taxes collected
- **WHEN** the user runs the taxes collected report over invoices with mixed HST and GST+PST snapshots
- **THEN** each invoice's row shows its own tax label(s) and amount(s) and the totals line sums every tax amount

#### Scenario: Report covers any number of taxes
- **WHEN** invoices in scope carry one, two, or three different taxes
- **THEN** the report has one column pair per tax present and each invoice's row fills only the columns for taxes it applied

### Requirement: Export report to PDF, Excel, and CSV
The system SHALL export the selected report's current rows to a user-chosen file in PDF, Excel, or CSV format, with the report title in the output and money shown to two decimals.

#### Scenario: Export to each format
- **WHEN** the user exports the previewed report as PDF, Excel, and CSV
- **THEN** each file contains the report title, the same column headers, and the same rows as the preview

### Requirement: One class per report
The system SHALL define each report as a single self-contained class carrying its title, filters, row query, and format writers, such that adding or editing a report requires only adding or editing that class.

#### Scenario: Add a report
- **WHEN** a developer adds a new report class and registers it
- **THEN** it appears on the Reports page and exports in all three formats with no other code changes
