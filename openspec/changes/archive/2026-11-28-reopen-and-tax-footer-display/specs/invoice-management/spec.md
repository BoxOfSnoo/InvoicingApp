# Spec Delta

## MODIFIED Requirements

### Requirement: Finalization assigns an immutable invoice number
The system SHALL assign a sequential invoice number in the format `Invoice` plus five zero-padded digits (e.g. Invoice00042) when an invoice is finalized. Finalized invoices SHALL NOT allow line edits, but SHALL be reopenable to draft.

#### Scenario: Sequential numbering
- **WHEN** Invoice00042 is finalized and then another draft is finalized
- **THEN** the next invoice is numbered Invoice00043

#### Scenario: Edit finalized invoice
- **WHEN** the user attempts to edit lines of a finalized invoice
- **THEN** editing is refused

#### Scenario: Reopen a finalized invoice
- **WHEN** the user reopens finalized invoice Invoice00042
- **THEN** the invoice becomes a draft with no number, its lines are editable again, and its tax snapshot is cleared

#### Scenario: Re-finalize a reopened invoice
- **WHEN** the user re-finalizes a reopened invoice
- **THEN** it is assigned the next sequential invoice number

#### Scenario: Paid invoices are not reopenable
- **WHEN** the user attempts to reopen a paid invoice
- **THEN** reopening is refused and the invoice stays paid with its payment date

## ADDED Requirements

### Requirement: Tax line labels show the percentage
The system SHALL label each tax total line with the tax name and its rate as a percentage (e.g. "HST (13%)") on the invoice screen.

#### Scenario: Tax label with percentage
- **WHEN** an invoice totals block renders a 13% HST tax
- **THEN** the tax line is labeled "HST (13%)"
