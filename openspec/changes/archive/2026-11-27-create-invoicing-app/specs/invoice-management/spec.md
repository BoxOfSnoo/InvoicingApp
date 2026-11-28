# Spec Delta

## Purpose

Creation, editing, numbering, totals, and lifecycle of invoices persisted in the application database.

## ADDED Requirements

### Requirement: Create draft invoice
The system SHALL allow creating a draft invoice for an active customer, with invoice date and free-text notes.

#### Scenario: New invoice
- **WHEN** the user creates an invoice for customer "Acme" with today's date
- **THEN** a draft invoice appears, editable, with no lines

### Requirement: Edit detail lines
The system SHALL allow adding, editing, and removing lines on a draft invoice, each line having description, quantity, and unit price, with the line total computed as quantity times unit price.

#### Scenario: Editable line total
- **WHEN** the user sets quantity 3 and unit price 20.00 on a line
- **THEN** the line total shows 60.00 and the invoice subtotal updates to include it

### Requirement: Invoice totals follow customer tax treatment
The system SHALL compute and display subtotal, each applicable tax total (HST alone, or GST and PST separately), and grand total, using the invoiced customer's tax treatment.

#### Scenario: Totals update on line change
- **WHEN** a line is removed from a draft invoice
- **THEN** subtotal, tax totals, and grand total recompute immediately

### Requirement: Finalization assigns an immutable invoice number
The system SHALL assign a sequential invoice number in the format `Invoice` plus five zero-padded digits (e.g. Invoice00042) when an invoice is finalized. Finalized invoices SHALL NOT allow line edits.

#### Scenario: Sequential numbering
- **WHEN** Invoice00042 is finalized and then another draft is finalized
- **THEN** the next invoice is numbered Invoice00043

### Requirement: Invoice number counter is user-settable
The system SHALL expose the next invoice number in settings and SHALL allow the user to change it to continue an existing numbering series. The system SHALL NOT assign a number already held by a stored invoice.

#### Scenario: Continue an existing series
- **WHEN** the user sets the next number to 1042 and finalizes a draft
- **THEN** the invoice is numbered Invoice01042 and the counter advances to 1043

#### Scenario: Counter set to an assigned number
- **WHEN** the user sets the next number to a number already used by a stored invoice
- **THEN** the setting is refused with an explanatory message

#### Scenario: Edit finalized invoice
- **WHEN** the user attempts to edit lines of a finalized invoice
- **THEN** editing is refused

### Requirement: Mark invoice paid
The system SHALL allow marking a finalized invoice as paid with a payment date, after which it is no longer payable.

#### Scenario: Record payment
- **WHEN** the user marks invoice Invoice00042 paid with a payment date
- **THEN** the invoice shows paid status with that date and is excluded from outstanding balance views

### Requirement: Drafts can be deleted
The system SHALL allow deleting a draft invoice with all its lines. The system SHALL NOT allow deleting finalized or paid invoices.

#### Scenario: Delete a draft
- **WHEN** the user deletes a draft invoice
- **THEN** the invoice and its lines are removed and it no longer appears in the list

#### Scenario: Delete a finalized invoice
- **WHEN** the user attempts to delete a finalized invoice
- **THEN** deletion is refused

### Requirement: Finalization snapshots pricing and tax
The system SHALL store each invoice's line unit prices and the customer's tax treatment at finalization. Later changes to the customer's rates or tax treatment SHALL NOT alter any stored invoice's totals or exports.

#### Scenario: Customer tax profile changed after finalization
- **WHEN** invoice Invoice00042 is finalized under HST 13% and the customer is later changed to GST+PST
- **THEN** invoice Invoice00042 still shows HST 13% totals on screen and in exports
