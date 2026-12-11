# Spec Delta

## MODIFIED Requirements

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
