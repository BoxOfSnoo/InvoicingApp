# Spec Delta

## Purpose

Customer records carrying billing details, per-customer rates, and Canadian tax treatment used by invoice totals.

## ADDED Requirements

### Requirement: Maintain customer billing details
The system SHALL allow creating, editing, and deactivating customer records with billing name, address, and email. The system SHALL NOT allow deleting a customer that is referenced by any invoice.

#### Scenario: Delete referenced customer
- **WHEN** the user attempts to delete a customer that appears on an existing invoice
- **THEN** deletion is refused with an explanatory message

#### Scenario: Deactivate customer
- **WHEN** the user deactivates a customer
- **THEN** it is excluded from new-invoice customer selection but its past invoices remain unchanged

### Requirement: Per-customer rate
Each customer record SHALL have an hourly rate that the system applies as the default unit price when time-based lines are added to that customer's invoice.

#### Scenario: Rate applied to imported time entry
- **WHEN** a time entry is added to a draft invoice for a customer whose rate is 85.00
- **THEN** the line's unit price defaults to 85.00 and remains editable

### Requirement: Per-customer tax treatment
Each customer record SHALL specify exactly one tax treatment: HST with a single rate, or GST+PST with a rate for each. Invoice tax totals SHALL follow the customer's treatment.

#### Scenario: HST customer invoice totals
- **WHEN** an invoice is created for a customer with HST 13%
- **THEN** the invoice shows one tax line totaling 13% of the subtotal

#### Scenario: GST+PST customer invoice totals
- **WHEN** an invoice is created for a customer with GST 5% and PST 7%
- **THEN** the invoice shows separate GST and PST tax totals
