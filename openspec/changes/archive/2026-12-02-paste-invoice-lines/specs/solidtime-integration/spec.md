# Spec Delta

## MODIFIED Requirements

### Requirement: Selected entries become invoice lines
The system SHALL add user-selected entries as lines on a draft invoice, storing the entry's date in the line's date field, the entry's description in the line's description, the entry's hours as quantity, and the entry's billable rate as default unit price, falling back to the customer's rate when the entry carries none.

#### Scenario: Add entries to draft
- **WHEN** the user selects 3 entries totaling 11.5 hours — two carrying billable rate 85.00, one carrying none — for a customer with rate 90.00
- **THEN** lines totaling quantity 11.5 are added, unit price 85.00 on the rated entries and 90.00 on the unrated one, all editable

#### Scenario: Entry date is stored unformatted
- **WHEN** an entry dated 2026-10-27 becomes a line
- **THEN** the line's date field holds that date and the exported line reads "Oct-27 – <description> (<time spent>)"
