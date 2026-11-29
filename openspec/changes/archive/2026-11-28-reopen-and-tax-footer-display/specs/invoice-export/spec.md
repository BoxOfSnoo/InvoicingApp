# Spec Delta

## MODIFIED Requirements

### Requirement: Per-tax registration numbers on exports
Invoice exports SHALL label each tax line with the tax name and its rate as a percentage (e.g. "HST (13%)"), and SHALL print each applied tax's registration number in the invoice footer when the snapshotted tax carries one, and SHALL show the invoiced customer's payment terms.

#### Scenario: Export with per-tax registrations
- **WHEN** a finalized invoice under GST 5% and PST 7% is exported and both taxes have registration numbers
- **THEN** the export shows a "GST (5%)" line and a "PST (7%)" line, and both registration numbers appear in the invoice footer, and the customer's payment terms appear as the payment terms

#### Scenario: Long registration number is fully visible
- **WHEN** a finalized invoice under HST 13% with registration "84561 9270 RT0001" is exported to PDF
- **THEN** the full registration number appears unwrapped in the footer, and the tax line label is "HST (13%)"
