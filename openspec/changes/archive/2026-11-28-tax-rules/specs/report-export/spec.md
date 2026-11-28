# Spec Delta

## MODIFIED Requirements

### Requirement: Taxes collected report
The system SHALL provide a taxes collected report showing one row per invoice with each applied tax's label and amount taken from the invoice's tax snapshot, plus a totals line summing each tax column, and SHALL support optional filters: a specific customer and a year.

#### Scenario: Taxes collected
- **WHEN** the user runs the taxes collected report over invoices with mixed HST and GST+PST snapshots
- **THEN** each invoice's row shows its own tax label(s) and amount(s) and the totals line sums every tax amount

#### Scenario: Report covers any number of taxes
- **WHEN** invoices in scope carry one, two, or three different taxes
- **THEN** the report has one column pair per tax present and each invoice's row fills only the columns for taxes it applied
