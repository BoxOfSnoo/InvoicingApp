# Spec Delta

## ADDED Requirements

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

## MODIFIED Requirements

### Requirement: Finalization assigns an immutable invoice number
The system SHALL assign an invoice number at finalization: `Invoice` plus the draft's stored number left-padded to five digits when one is set, otherwise `Invoice` plus the counter's next number zero-padded to five digits (e.g. Invoice00042). Finalization SHALL be refused with a warning naming the number when the number being assigned is already used by a stored invoice; the invoice SHALL remain a draft with no state changed. Finalized invoices SHALL NOT allow line edits, but SHALL be reopenable to draft, and reopening SHALL release the number.

#### Scenario: Sequential numbering
- **WHEN** Invoice00042 is finalized and then another draft is finalized
- **THEN** the next invoice is numbered Invoice00043

#### Scenario: Preset number is used at finalization
- **WHEN** a draft stored with number "2026-042" is finalized
- **THEN** the invoice is finalized as "Invoice2026-042"

#### Scenario: Short preset number is padded
- **WHEN** a draft stored with number "42" is finalized
- **THEN** the invoice is finalized as Invoice00042

#### Scenario: Number already used refuses finalization
- **WHEN** a draft stored with number "00042" is finalized and a stored invoice already holds Invoice00042
- **THEN** finalization is refused with a warning naming Invoice00042, and the invoice remains a draft

#### Scenario: Edit finalized invoice
- **WHEN** the user attempts to edit lines of a finalized invoice
- **THEN** editing is refused

#### Scenario: Reopen a finalized invoice
- **WHEN** the user reopens finalized invoice Invoice00042
- **THEN** the invoice becomes a draft with no number, its lines are editable again, and its tax snapshot is cleared

#### Scenario: Re-finalize a reopened invoice
- **WHEN** the user re-finalizes a reopened invoice without setting a number
- **THEN** it is assigned the next sequential invoice number

#### Scenario: Paid invoices are not reopenable
- **WHEN** the user attempts to reopen a paid invoice
- **THEN** reopening is refused and the invoice stays paid with its payment date
