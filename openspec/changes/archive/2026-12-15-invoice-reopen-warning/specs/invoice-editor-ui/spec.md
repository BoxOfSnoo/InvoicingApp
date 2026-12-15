# Spec Delta

## ADDED Requirements

### Requirement: Persistent invoice history note
The invoice screen SHALL show, directly above the bottom action buttons, a boxed note listing the selected invoice's numbering history whenever that invoice has history: each retired number with its retirement date and the solidtime tags left on the time entries. The note SHALL remain visible across reloads and selections, independent of transient status messages, and SHALL NOT be shown for invoices without history.

#### Scenario: Note appears after reopening
- **WHEN** a finalized invoice is reopened and confirmed
- **THEN** a boxed note above the action buttons lists the retired number, its retirement date, and the tags left on solidtime entries

#### Scenario: Note persists across reloads
- **WHEN** the app reloads and the reopened invoice is selected
- **THEN** the history note is still shown

#### Scenario: No note without history
- **WHEN** an invoice that has never been reopened is selected
- **THEN** no history note is shown

#### Scenario: Multiple retirements are listed
- **WHEN** an invoice with two retired numbers is selected
- **THEN** the note lists both retired numbers with their dates and tags
