# Spec Delta

## MODIFIED Requirements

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