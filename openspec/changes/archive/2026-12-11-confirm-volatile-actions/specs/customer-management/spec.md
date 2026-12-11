# Spec Delta

## MODIFIED Requirements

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
