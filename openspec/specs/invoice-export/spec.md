# invoice-export Specification

## Purpose

Renders invoices on screen and exports them to PDF (QuestPDF) and Excel.

## Requirements

### Requirement: On-screen invoice view
The system SHALL display a printable rendering of an invoice showing business profile, customer billing details, lines, subtotal, one tax line per applied tax (from the snapshot for finalized invoices, from the customer's selection for drafts), and grand total.

#### Scenario: View invoice
- **WHEN** the user opens invoice Invoice00042
- **THEN** all line items and computed totals are displayed

### Requirement: Export to PDF
The system SHALL export an invoice to a PDF file using QuestPDF. The default filename SHALL be the invoice number for finalized and paid invoices (e.g. Invoice00042.pdf); for draft invoices it SHALL be `Invoice<number>-draft`, where `<number>` is the draft's stored number, or the suggested next number (the editor watermark) when the draft carries no number.

#### Scenario: Export finalized invoice
- **WHEN** the user exports finalized invoice Invoice00042 as PDF
- **THEN** a PDF named Invoice00042.pdf is written, matching the on-screen content

#### Scenario: Export draft with a preset number
- **WHEN** the user exports a draft stored with number 00007 as PDF
- **THEN** the save dialog suggests Invoice00007-draft.pdf

#### Scenario: Export draft without a number
- **WHEN** the user exports a draft with no stored number as PDF while the watermark suggests 00003
- **THEN** the save dialog suggests Invoice00003-draft.pdf, regardless of the draft's row id

### Requirement: Export to Excel
The system SHALL export an invoice to an .xlsx file containing the same header, line, and total data as the PDF, defaulting the filename the same way as the PDF export.

#### Scenario: Export to Excel
- **WHEN** the user exports the invoice as Excel
- **THEN** an .xlsx file is written with one row per line plus subtotal, tax totals, and grand total

### Requirement: Regenerate any stored invoice
The system SHALL allow regenerating (re-exporting to PDF and Excel) any stored invoice — draft, finalized, or paid — on demand from current stored data.

#### Scenario: Regenerate a finalized invoice
- **WHEN** the user regenerates finalized invoice Invoice00042 to PDF
- **THEN** a new PDF named Invoice00042.pdf is written from the stored invoice data

### Requirement: Export preserves cents
Exported amounts SHALL match on-screen amounts exactly, rounded to two decimal places.

#### Scenario: Rounding consistency
- **WHEN** an invoice line totals 33.333
- **THEN** screen and both exports show 33.33

### Requirement: Per-tax registration numbers on exports
Invoice exports SHALL label each tax line with the tax name and its rate as a percentage (e.g. "HST (13%)"), and SHALL print each applied tax's registration number in the invoice footer when the snapshotted tax carries one, and SHALL show the invoiced customer's payment terms.

#### Scenario: Export with per-tax registrations
- **WHEN** a finalized invoice under GST 5% and PST 7% is exported and both taxes have registration numbers
- **THEN** the export shows a "GST (5%)" line and a "PST (7%)" line, and both registration numbers appear in the invoice footer, and the customer's payment terms appear as the payment terms

#### Scenario: Long registration number is fully visible
- **WHEN** a finalized invoice under HST 13% with registration "84561 9270 RT0001" is exported to PDF
- **THEN** the full registration number appears unwrapped in the footer, and the tax line label is "HST (13%)"

### Requirement: Modern Accent header shows the business address
The Modern Accent invoice theme SHALL show the business profile's address inside its colored header band, beneath the business name, in addition to the business name and invoice number it already shows.

#### Scenario: Modern Accent header includes address
- **WHEN** an invoice is rendered with the Modern Accent theme
- **THEN** the colored header band displays the business name, the business address beneath it, and the invoice number

#### Scenario: Theme preview matches the export
- **WHEN** the Settings theme preview renders a Modern Accent sample invoice
- **THEN** the preview's header band includes the sample business address, matching the exported PDF

### Requirement: Invoice numbers are displayed with the Invoice prefix
Stored invoice numbers are bare digits. Every presentation of a number SHALL add the `Invoice` prefix: PDF themes render it as "Invoice <number>" (with a space), and export save-dialog filenames use "Invoice<number>" (no space). Numbers that already carry the prefix (legacy rows stored before bare-number storage) SHALL be presented as-is and never double-prefixed. Excel exports show the stored number as-is.

#### Scenario: PDF shows the prefixed number
- **WHEN** an invoice stored with bare number 00042 is exported to PDF
- **THEN** the theme renders "Invoice 00042"

#### Scenario: Filename carries the prefix without a space
- **WHEN** the export save dialog suggests a filename for finalized invoice 00042
- **THEN** it suggests "Invoice00042.pdf"

#### Scenario: Legacy numbers are not double-prefixed
- **WHEN** an invoice stored as "Invoice00031" is exported
- **THEN** the PDF shows "Invoice00031" and the filename is "Invoice00031.pdf"

#### Scenario: Excel shows the stored number
- **WHEN** an invoice stored with bare number 00042 is exported to Excel
- **THEN** the number cell shows "00042"
