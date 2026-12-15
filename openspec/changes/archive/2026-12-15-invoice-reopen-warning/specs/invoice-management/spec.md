# Spec Delta

## MODIFIED Requirements

### Requirement: Finalized invoices are locked but reopenable
Finalized invoices SHALL NOT allow line edits, but SHALL be reopenable to draft, and reopening SHALL release the number, retiring it permanently. The system SHALL ask for confirmation before reopening, and the confirmation SHALL state that the invoice number will be retired and never reused. Declining or closing the confirmation SHALL leave the invoice unchanged.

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

## ADDED Requirements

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
