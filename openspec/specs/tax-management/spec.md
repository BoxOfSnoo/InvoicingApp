# tax-management Specification

## Purpose

User-maintained list of taxes (name, rate, registration number) that customers select and invoices apply, covering the Canadian GST / PST / QST / HST model by convention rather than hard-coded cases.

## Requirements

### Requirement: Maintain the tax list
The system SHALL allow creating, editing, and deleting taxes, each with a name, a rate, and an optional registration number. A tax SHALL NOT be deletable while any active customer selects it or any stored invoice snapshot includes it; the system SHALL report the refusal.

#### Scenario: Add a tax
- **WHEN** the user adds a tax named "HST (ON)" with rate 13% and registration "123456789"
- **THEN** it appears in the tax list and is selectable on customers

#### Scenario: Delete a tax in use
- **WHEN** the user attempts to delete a tax that a customer still selects
- **THEN** deletion is refused with an explanatory message

#### Scenario: Edit a tax in use
- **WHEN** the user renames a tax that stored invoice snapshots include
- **THEN** the edit is saved and the stored snapshots are unchanged

### Requirement: Taxes tab in Settings
The system SHALL provide a Taxes tab in Settings showing all taxes with their name, rate, and registration number, with add, edit, and delete actions.

#### Scenario: Open the Taxes tab
- **WHEN** the user opens Settings and selects the Taxes tab
- **THEN** all taxes are listed with their rates and registration numbers

### Requirement: Taxes apply per province
Each tax SHALL carry an optional comma-separated list of province codes (e.g. "AB, MB"). A tax with a blank province list SHALL NOT be auto-selected by customer province; taxes listing the customer's province SHALL be.

#### Scenario: Auto-select taxes from province
- **WHEN** the user enters province "BC" on a customer whose taxes include a GST tax with provinces "AB, BC" and a PST tax with provinces "BC"
- **THEN** both taxes are checked automatically and the user may still adjust the checkboxes before saving

#### Scenario: Blank tax provinces never auto-select
- **WHEN** a tax has no provinces and the user enters any customer province
- **THEN** the tax's checkbox state is left unchanged

### Requirement: Migration from tax treatments
On first start with the new version, the system SHALL create one tax per distinct tax treatment found in existing data — an HST treatment becomes a tax named "HST" with its rate, a GST+PST treatment becomes "GST" and "PST" taxes — carrying over any matching registration numbers from the business profile, and SHALL convert existing invoice snapshots so stored invoices render exactly as before. Existing customers SHALL select the taxes corresponding to their previous treatment.

#### Scenario: Upgrade with existing customers
- **WHEN** the app starts against a database where a customer has HST 13% and another has GST 5% + PST 7%
- **THEN** the tax list contains HST 13%, GST 5%, PST 7%, each customer selects the corresponding taxes, and previously finalized invoices show unchanged totals
