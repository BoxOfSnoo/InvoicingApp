# Spec Delta

## MODIFIED Requirements

### Requirement: Edit detail lines
The system SHALL allow adding, editing, and removing lines on a draft invoice, each line having date, reference, description, quantity, and unit price, with the line total computed as quantity times unit price. Date and reference SHALL be optional; the date SHALL be an actual date value stored unformatted, and printed/exported lines SHALL render it as `MMM-dd` composed with the reference and description, omitting empty parts.

#### Scenario: Editable line total
- **WHEN** the user sets quantity 3 and unit price 20.00 on a line
- **THEN** the line total shows 60.00 and the invoice subtotal updates to include it

#### Scenario: Edit date and reference
- **WHEN** the user sets October 30 2026 in a line's date field and "4084" into its reference field on a draft
- **THEN** both values are stored with the line and survive save, reopen, and re-save

#### Scenario: Exported line composes date and reference
- **WHEN** an invoice line with date October 30 2026, reference "4084", and description "Swiss Connection" is printed or exported
- **THEN** the line reads "Oct-30 – 4084 Swiss Connection"
