# Spec Delta

## Purpose

Renders invoices on screen and exports them to PDF (QuestPDF) and Excel.

## ADDED Requirements

### Requirement: On-screen invoice view
The system SHALL display a printable rendering of an invoice showing business profile, customer billing details, lines, subtotal, tax totals per the customer's tax treatment, and grand total.

#### Scenario: View invoice
- **WHEN** the user opens invoice Invoice00042
- **THEN** all line items and computed totals are displayed

### Requirement: Export to PDF
The system SHALL export an invoice to a PDF file, defaulting the filename to the invoice number (e.g. Invoice00042.pdf), using QuestPDF.

#### Scenario: Export finalized invoice
- **WHEN** the user exports finalized invoice Invoice00042 as PDF
- **THEN** a PDF named Invoice00042.pdf is written, matching the on-screen content

### Requirement: Export to Excel
The system SHALL export an invoice to an .xlsx file containing the same header, line, and total data as the PDF.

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
