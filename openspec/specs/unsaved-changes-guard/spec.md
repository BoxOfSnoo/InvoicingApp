# unsaved-changes-guard Specification

## Purpose

Protects user work in the invoice and customer editors: leaving the editor, switching modules, or closing the app with unsaved edits prompts Save / Discard / Cancel instead of silently discarding.

## Requirements

### Requirement: Invoice editor guards unsaved edits
While the invoice editor holds a draft (or an unsaved new draft) with edits that have not been saved, the system SHALL prompt before the edits would be left behind: selecting another invoice, starting a new draft, switching to another module, or closing the app. The prompt SHALL offer Save (persist, then proceed), Discard (proceed without saving), and Cancel (stay on the invoice, nothing lost). Finalized or paid invoices and unchanged drafts SHALL NOT prompt.

#### Scenario: Selecting another invoice with unsaved edits
- **WHEN** the user edits a draft's lines or fields without saving and then selects another invoice
- **THEN** the app prompts Save / Discard / Cancel before showing the other invoice

#### Scenario: Switching modules with unsaved edits
- **WHEN** the invoice editor has unsaved edits and the user selects another module in the sidebar
- **THEN** the app prompts before leaving; Cancel keeps the user on the invoice module with the edits intact

#### Scenario: Closing the app with unsaved edits
- **WHEN** the invoice editor has unsaved edits and the user closes the app window
- **THEN** the app prompts before closing; Cancel keeps the app open with the edits intact

#### Scenario: Save choice persists and proceeds
- **WHEN** the user chooses Save on the prompt
- **THEN** the draft is persisted with the unsaved edits and the app proceeds to the selected target

#### Scenario: Unchanged drafts do not prompt
- **WHEN** the user selects another invoice or switches modules with no edits since the last save or load
- **THEN** no prompt appears and the app proceeds directly

### Requirement: Customer editor guards unsaved edits
While the customer form holds a saved customer or an in-progress new customer with edits that have not been saved, the system SHALL prompt before the edits would be left behind: selecting another customer, starting a new customer, switching to another module, or closing the app. The prompt SHALL offer Save, Discard, and Cancel with the same meanings as the invoice editor's. Unchanged forms SHALL NOT prompt.

#### Scenario: Selecting another customer with unsaved edits
- **WHEN** the user edits customer fields without saving and then selects another customer in the list
- **THEN** the app prompts Save / Discard / Cancel before loading the other customer

#### Scenario: New customer in progress
- **WHEN** the user has typed details for a new customer (none selected) and switches modules
- **THEN** the app prompts before leaving; Discard drops the typed details

#### Scenario: Closing the app with unsaved customer edits
- **WHEN** the customer form has unsaved edits and the user closes the app window
- **THEN** the app prompts before closing; Cancel keeps the app open with the edits intact

#### Scenario: Unchanged forms do not prompt
- **WHEN** the user selects another customer or switches modules with no edits since the last save or load
- **THEN** no prompt appears and the app proceeds directly
