# Spec Delta

## MODIFIED Requirements

### Requirement: SQLite storage without external services
The system SHALL store all application data (business profile, customers, invoices, settings) in a single SQLite database file requiring no installed server — except solidtime credentials, which SHALL be persisted in the OS credential store, not the database.

#### Scenario: Fresh start
- **WHEN** the app starts with no database file present
- **THEN** it creates the database and schema automatically

#### Scenario: Settings row holds no secrets
- **WHEN** settings are saved with solidtime credentials entered
- **THEN** the settings row stores non-secret fields only; the password and token columns remain empty

## ADDED Requirements

### Requirement: Credentials are not persisted in the database
The system SHALL NOT write solidtime credentials (connection password, API personal token, OAuth access/refresh tokens) to the application database. The system SHALL NOT write any other user secret to the database.

#### Scenario: Save with credentials entered
- **WHEN** the user saves settings with a new solidtime password or API token
- **THEN** the value is written to the OS credential store and the corresponding database column stays empty
