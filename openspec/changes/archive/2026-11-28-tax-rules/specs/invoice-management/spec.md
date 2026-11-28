# Spec Delta

## MODIFIED Requirements

### Requirement: Invoice totals follow customer tax treatment
The system SHALL compute and display subtotal, one tax total per tax selected by the invoiced customer (each on the subtotal, never compounded), and grand total. Drafts SHALL recompute live from the customer's current tax selection.

#### Scenario: Totals update on line change
- **WHEN** a line is removed from a draft invoice
- **THEN** subtotal, each tax total, and grand total recompute immediately

#### Scenario: Taxes never compound
- **WHEN** a customer selects two taxes of 5% and 7% and the subtotal is 100.00
- **THEN** the tax totals are 5.00 and 7.00, and the grand total is 112.00

### Requirement: Finalization snapshots pricing and tax
The system SHALL store each invoice's line unit prices and, at finalization, each applied tax's name, rate, and registration number. Later changes to taxes or to the customer's tax selection SHALL NOT alter any stored invoice's totals, tax labels, or registration numbers shown on exports.

#### Scenario: Customer tax profile changed after finalization
- **WHEN** invoice Invoice00042 is finalized under HST 13% and the customer is later changed to select GST + PST
- **THEN** invoice Invoice00042 still shows HST 13% totals on screen and in exports

#### Scenario: Tax renamed after finalization
- **WHEN** the tax named "HST" is renamed "HST (ON)" after Invoice00042 was finalized
- **THEN** invoice Invoice00042 still shows the tax under its snapshotted name
