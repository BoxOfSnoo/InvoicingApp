# customer-management Specification

## Purpose

Customer records carrying billing details, per-customer rates, and Canadian tax treatment used by invoice totals.

## Requirements
### Requirement: Maintain customer billing details
The system SHALL allow creating, editing, and deactivating customer records with billing name, address, and email. The system SHALL ask for confirmation before deleting a customer; declining SHALL leave the customer unchanged. The system SHALL NOT allow deleting a customer that is referenced by any invoice.

#### Scenario: Delete referenced customer
- **WHEN** the user attempts to delete a customer that appears on an existing invoice
- **THEN** deletion is refused with an explanatory message

#### Scenario: Deactivate customer
- **WHEN** the user deactivates a customer
- **THEN** it is excluded from new-invoice customer selection but its past invoices remain unchanged

#### Scenario: Deleting a customer requires confirmation
- **WHEN** the user deletes a customer and confirms
- **THEN** the customer record is removed from the list

#### Scenario: Declining the delete confirmation
- **WHEN** the user opens the delete confirmation and declines (or closes the dialog)
- **THEN** the customer remains, with no state change

### Requirement: Per-customer rate
Each customer record SHALL have an hourly rate that the system applies as the default unit price when time-based lines are added to that customer's invoice.

#### Scenario: Rate applied to imported time entry
- **WHEN** a time entry is added to a draft invoice for a customer whose rate is 85.00
- **THEN** the line's unit price defaults to 85.00 and remains editable

### Requirement: Per-customer tax treatment
Each customer record SHALL select zero or more taxes from the tax list. Invoice tax totals SHALL apply each selected tax to the invoice subtotal; taxes SHALL NOT compound (no tax on tax).

#### Scenario: Multiple taxes customer invoice totals
- **WHEN** an invoice is created for a customer selecting GST 5% and PST 7%
- **THEN** the invoice shows a GST total of 5% and a PST total of 7% of the subtotal, and the grand total is subtotal plus both

#### Scenario: HST customer invoice totals
- **WHEN** an invoice is created for a customer whose single selected tax is HST 13%
- **THEN** the invoice shows one tax line totaling 13% of the subtotal

#### Scenario: GST+PST customer invoice totals
- **WHEN** an invoice is created for a customer selecting GST 5% and PST 7%
- **THEN** the invoice shows separate GST and PST tax totals

#### Scenario: Customer with no taxes
- **WHEN** an invoice is created for a customer selecting no taxes
- **THEN** the invoice shows no tax lines and the grand total equals the subtotal

### Requirement: Per-customer payment terms
Each customer record SHALL have payment terms, defaulting to "Due on receipt", with common NET options offered (e.g. Net 15, Net 30, Net 60). Invoice exports SHALL use the invoiced customer's payment terms.

#### Scenario: Payment terms on export
- **WHEN** a finalized invoice is exported for a customer whose payment terms are "Net 30"
- **THEN** the export shows "Net 30" as the payment terms

### Requirement: Per-customer province
Each customer record SHALL have an optional province code. Entering a province SHALL automatically check the taxes whose province list contains that code; the resulting selection SHALL remain manually editable. Blank or absent province SHALL leave the tax selection unchanged.

#### Scenario: Province auto-checks taxes
- **WHEN** the customer's province is set to "BC" and the tax list contains GST with provinces "AB, BC" and PST with provinces "BC"
- **THEN** both taxes are checked, and the user may still uncheck either or check additional taxes

#### Scenario: Province cleared
- **WHEN** the customer's province field is cleared
- **THEN** the tax selection is left unchanged

### Requirement: Per-customer time rounding
Each customer record SHALL have time-rounding options: an increment (none, 15 minutes, or 30 minutes) and a direction (up or nearest). The default SHALL be 15 minutes up with a 5-minute grace, matching the app's historical quarter-hour ceiling behavior. The system SHALL apply the selected customer's rounding to tracked time entry hours when they are pulled from the solidtime API for that customer's invoice.

#### Scenario: Default rounding preserves quarter-hour ceiling
- **WHEN** a customer keeps the default options and an API entry lasts 13 minutes
- **THEN** the entry is billed as 0.25 hours, and an entry lasting 4 minutes is billed as 0 hours

#### Scenario: Nearest rounding
- **WHEN** the customer's rounding is 15 minutes nearest and an API entry lasts 22 minutes
- **THEN** the entry is billed as 0.25 hours

#### Scenario: No rounding
- **WHEN** the customer's rounding increment is none and an API entry lasts 13 minutes
- **THEN** the entry is billed as its exact duration
