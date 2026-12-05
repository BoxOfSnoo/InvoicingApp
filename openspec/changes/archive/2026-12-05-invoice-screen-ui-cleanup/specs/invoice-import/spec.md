# Spec Delta

## ADDED Requirements

### Requirement: Keyboard paste shortcut
The system SHALL start the clipboard paste flow when the user presses Ctrl+V (Cmd+V on macOS) while the invoice screen is focused, performing the same steps as picking paste lines from the import menu, including the column-mapping picker for unexpected layouts. The shortcut SHALL be restricted to draft invoices, like paste in general.

#### Scenario: Ctrl+V pastes clipboard rows
- **WHEN** the user presses Ctrl+V on Windows or Linux while the invoice screen is focused outside a text field and the clipboard holds tab-separated rows
- **THEN** the same lines are added as a menu paste, or the mapping picker opens for unexpected layouts

#### Scenario: Cmd+V on macOS
- **WHEN** the user presses Cmd+V on macOS under the same conditions
- **THEN** the same paste happens

#### Scenario: Text fields keep their own paste
- **WHEN** the user presses Ctrl+V while a text field on the invoice screen, such as a line description, has focus
- **THEN** the clipboard is pasted into that field and no invoice lines are added

#### Scenario: Shortcut on a finalized invoice
- **WHEN** the user presses the shortcut while a finalized invoice is selected
- **THEN** no lines are added and the user is told pasting requires a draft
