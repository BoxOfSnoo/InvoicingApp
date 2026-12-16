# invoice-management Specification

## Purpose

Creation, editing, numbering, totals, and lifecycle of invoices persisted in the application database.

## Requirements

### Requirement: Create draft invoice
The system SHALL allow creating a draft invoice for an active customer, with invoice date and free-text notes.

#### Scenario: New invoice
- **WHEN** the user creates an invoice for customer "Acme" with today's date
- **THEN** a draft invoice appears, editable, with no lines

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

### Requirement: Invoice totals follow customer tax treatment
The system SHALL compute and display subtotal, one tax total per tax selected by the invoiced customer (each on the subtotal, never compounded), and grand total. Drafts SHALL recompute live from the customer's current tax selection.

#### Scenario: Totals update on line change
- **WHEN** a line is removed from a draft invoice
- **THEN** subtotal, each tax total, and grand total recompute immediately

#### Scenario: Taxes never compound
- **WHEN** a customer selects two taxes of 5% and 7% and the subtotal is 100.00
- **THEN** the tax totals are 5.00 and 7.00, and the grand total is 112.00

### Requirement: Finalization assigns an immutable invoice number
The system SHALL assign an invoice number at finalization as bare digits: the draft's stored number left-padded to five digits when one is set, otherwise the counter's next number zero-padded to five digits (e.g. 00042). The `Invoice` prefix is display-only (PDF themes and export filenames) and SHALL NOT be stored. Finalization SHALL be refused with a warning naming the number when the number being assigned is already used by a stored invoice; the invoice SHALL remain a draft with no state changed.

#### Scenario: Sequential numbering
- **WHEN** 00042 is finalized and then another draft is finalized
- **THEN** the next invoice is numbered 00043

#### Scenario: Preset number is used at finalization
- **WHEN** a draft stored with number "2026-042" is finalized
- **THEN** the invoice is finalized as "2026-042"

#### Scenario: Short preset number is padded
- **WHEN** a draft stored with number "42" is finalized
- **THEN** the invoice is finalized as 00042

#### Scenario: Number already used refuses finalization
- **WHEN** a draft stored with number "00042" is finalized and a stored invoice already holds 00042
- **THEN** finalization is refused with a warning naming 00042, and the invoice remains a draft

### Requirement: Finalized invoices are locked but reopenable
Finalized invoices SHALL NOT allow line edits, but SHALL be reopenable to draft, and reopening SHALL release the number, recording it in the invoice's numbering history. The system SHALL ask for confirmation before reopening, and the confirmation SHALL state that the invoice number will be retired into the invoice's history. A retired number MAY be reassigned manually by entering it as a draft's preset number, except that a number held by a paid invoice SHALL never be reassigned. Declining or closing the confirmation SHALL leave the invoice unchanged.

#### Scenario: Edit finalized invoice
- **WHEN** the user attempts to edit lines of a finalized invoice
- **THEN** editing is refused

#### Scenario: Reopen a finalized invoice
- **WHEN** the user reopens finalized invoice Invoice00042 and confirms
- **THEN** the invoice becomes a draft with no number, its lines are editable again, its tax snapshot is cleared, and Invoice00042 is retired

#### Scenario: Declining the reopen confirmation
- **WHEN** the user opens the reopen confirmation and declines (or closes the dialog)
- **THEN** the invoice remains finalized with its number, and no state changes

#### Scenario: Re-finalize a reopened invoice
- **WHEN** the user re-finalizes a reopened invoice without setting a number
- **THEN** it is assigned the next sequential invoice number

#### Scenario: Paid invoices are not reopenable
- **WHEN** the user attempts to reopen a paid invoice
- **THEN** reopening is refused and the invoice stays paid with its payment date

#### Scenario: A paid invoice's number is never reassigned
- **WHEN** a draft stored with number 00042 is finalized and a paid invoice already holds 00042
- **THEN** finalization is refused with a warning naming 00042, and the draft remains a draft

#### Scenario: A retired number may be reassigned
- **WHEN** a finalized invoice holding 00042 is reopened (00042 retired into history) and a new draft stored with number 00042 is finalized
- **THEN** the draft finalizes as 00042 and both history entries remain recorded

### Requirement: Reopening records numbering history
When an invoice is reopened, the system SHALL record the retired number, the retirement date, and the solidtime tags finalization applies to that number (`invoiced`, the number, the invoice year) in the invoice's numbering history. History SHALL persist across saves and reloads, SHALL hold one entry per retirement, and SHALL be removed together with the invoice.

#### Scenario: Reopen records the retired number and tags
- **WHEN** finalized invoice Invoice00042, dated in 2026, is reopened and confirmed
- **THEN** its history holds an entry with number Invoice00042, tags `invoiced`, `Invoice00042`, `2026`, and the retirement date

#### Scenario: History survives reload
- **WHEN** the app reloads and the reopened draft is selected
- **THEN** its history entries are still present

#### Scenario: Multiple retirements accumulate
- **WHEN** an invoice is finalized as Invoice00001, reopened, re-finalized as Invoice00002, and reopened again
- **THEN** its history holds both Invoice00001 and Invoice00002

#### Scenario: History is deleted with the invoice
- **WHEN** a draft with history is deleted
- **THEN** its history entries are removed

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

### Requirement: Draft invoice number is settable and persisted
The system SHALL allow setting an invoice number on a draft invoice and SHALL persist it with the draft across saves and reloads. Clearing the number SHALL clear the stored value. Drafts without a number SHALL behave as before.

#### Scenario: Number survives save and reload
- **WHEN** the user enters "2026-042" in the draft's invoice number field and saves
- **THEN** the draft shows and stores "2026-042", and the value is still present after the draft is reselected

#### Scenario: Clearing the number
- **WHEN** the user clears a previously entered draft number and saves
- **THEN** the draft stores no number and the list shows it as a draft without a number

#### Scenario: Entered number is padded on save
- **WHEN** the user enters "42" in the draft's invoice number field and saves
- **THEN** the draft stores "00042" and still shows it after the draft is reselected

### Requirement: Preset numbers do not consume the counter
The system SHALL advance the invoice number counter only when finalization generates a number. Finalizing a draft with a preset number SHALL leave the counter unchanged.

#### Scenario: Counter unchanged after preset finalization
- **WHEN** the counter is at 42 and a draft preset to "2026-042" is finalized
- **THEN** the counter stays at 42 and the next generated number is Invoice00042

### Requirement: Mark invoice paid
The system SHALL allow marking a finalized invoice as paid with a payment date, after which it is no longer payable. The system SHALL ask for confirmation before marking an invoice paid; declining SHALL leave the invoice unchanged.

#### Scenario: Record payment
- **WHEN** the user marks invoice Invoice00042 paid with a payment date and confirms
- **THEN** the invoice shows paid status with that date and is excluded from outstanding balance views

#### Scenario: Declining the confirmation
- **WHEN** the user opens the mark-paid confirmation and declines (or closes the dialog)
- **THEN** the invoice remains finalized and payable, with no state change

### Requirement: Drafts can be deleted
The system SHALL allow deleting a draft invoice with all its lines. The system SHALL NOT allow deleting finalized or paid invoices. The system SHALL ask for confirmation before deleting a draft; declining SHALL leave the invoice unchanged.

#### Scenario: Delete a draft
- **WHEN** the user deletes a draft invoice and confirms
- **THEN** the invoice and its lines are removed and it no longer appears in the list

#### Scenario: Delete a finalized invoice
- **WHEN** the user attempts to delete a finalized invoice
- **THEN** deletion is refused

#### Scenario: Declining the delete confirmation
- **WHEN** the user opens the delete confirmation on a draft and declines (or closes the dialog)
- **THEN** the draft and its lines remain, with no state change

### Requirement: Finalization snapshots pricing and tax
The system SHALL store each invoice's line unit prices and, at finalization, each applied tax's name, rate, and registration number. Later changes to taxes or to the customer's tax selection SHALL NOT alter any stored invoice's totals, tax labels, or registration numbers shown on exports.

#### Scenario: Customer tax profile changed after finalization
- **WHEN** invoice Invoice00042 is finalized under HST 13% and the customer is later changed to select GST + PST
- **THEN** invoice Invoice00042 still shows HST 13% totals on screen and in exports

#### Scenario: Tax renamed after finalization
- **WHEN** the tax named "HST" is renamed "HST (ON)" after Invoice00042 was finalized
- **THEN** invoice Invoice00042 still shows the tax under its snapshotted name

### Requirement: Summary lines total from their children
The system SHALL compute a summary line's total as the sum of its children's quantities times the summary's unit price. A summary line's own quantity SHALL NOT contribute to its total while it has children. When a line gains its first child by demotion and that child has no quantity, the parent's quantity SHALL be copied onto the child and the parent's quantity SHALL become zero.

#### Scenario: Child quantity replaces the parent's
- **GIVEN** a draft line with quantity 5 and unit price 100.00
- **WHEN** an empty line is added and demoted under it, and the child's quantity is set to 2
- **THEN** the child shows quantity 2, the parent's quantity is zero, and the group total is 200.00

#### Scenario: Transfer on demote keeps the visible amount
- **GIVEN** a draft line with quantity 5 and unit price 100.00
- **WHEN** an empty line is demoted under it
- **THEN** the child receives quantity 5, the parent's quantity becomes zero, and the group total is unchanged at 500.00

#### Scenario: Demoting a line that already has quantity
- **GIVEN** line A with quantity 5 and unit price 100.00, followed by line B with quantity 2
- **WHEN** line B is demoted under line A
- **THEN** line B keeps quantity 2 and the group total is 200.00; line A's quantity does not contribute

#### Scenario: Exported summary matches on-screen summary
- **WHEN** an invoice with a summary line and children is exported
- **THEN** the exported summary quantity and total equal the on-screen rolled-up values

### Requirement: Tax line labels show the percentage
The system SHALL label each tax total line with the tax name and its rate as a percentage (e.g. "HST (13%)") on the invoice screen.

#### Scenario: Tax label with percentage
- **WHEN** an invoice totals block renders a 13% HST tax
- **THEN** the tax line is labeled "HST (13%)"
