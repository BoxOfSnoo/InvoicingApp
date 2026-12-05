# settings-ui Specification

## Purpose

Defines how the Settings screen is organized: the order and naming of its tabs, and how the mutually exclusive connection-mode field groups in the Connections tab are visually grouped and toggled.

## Requirements

### Requirement: Settings tab structure
The Settings screen SHALL present its tabs in this order: Database, Business Profile, Taxes, Numbering, Connections, Theme. The appearance tab SHALL be named "Theme" and SHALL host both the application theme selector and the invoice theme selector with its preview.

#### Scenario: Tab order
- **WHEN** the user opens Settings
- **THEN** the tabs appear left to right as Database, Business Profile, Taxes, Numbering, Connections, Theme

#### Scenario: Theme tab contents
- **WHEN** the user selects the Theme tab
- **THEN** the application theme selector and the invoice theme list with preview and save action are shown

### Requirement: Grouped connection-mode fields
In the Connections tab, the PostgreSQL fields and the solidtime API fields SHALL each be enclosed in their own bordered group, and only the group matching the selected connection mode SHALL be visible.

#### Scenario: PostgreSQL selected
- **WHEN** the user selects the PostgreSQL (direct) connection mode
- **THEN** only the bordered group with host, port, database, user, password, and extraction script fields is shown

#### Scenario: API selected
- **WHEN** the user selects the solidtime API connection mode
- **THEN** only the bordered group with endpoint, token/OAuth, and organization fields is shown
