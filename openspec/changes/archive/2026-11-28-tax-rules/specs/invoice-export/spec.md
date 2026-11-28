# Spec Delta

## MODIFIED Requirements

### Requirement: On-screen invoice view
The system SHALL display a printable rendering of an invoice showing business profile, customer billing details, lines, subtotal, one tax line per applied tax (from the snapshot for finalized invoices, from the customer's selection for drafts), and grand total.

#### Scenario: View invoice
- **WHEN** the user opens invoice Invoice00042
- **THEN** all line items and computed totals are displayed

## ADDED Requirements

### Requirement: Per-tax registration numbers on exports
Invoice exports SHALL print each applied tax's registration number beside its tax line when the snapshotted tax carries one, and SHALL show the invoiced customer's payment terms.

#### Scenario: Export with per-tax registrations
- **WHEN** a finalized invoice under GST 5% and PST 7% is exported and both taxes have registration numbers
- **THEN** the export shows a GST line with its registration number and a PST line with its registration number, and the customer's payment terms appear as the payment terms
