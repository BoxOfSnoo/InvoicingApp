# Spec Delta

## ADDED Requirements

### Requirement: Solidtime credentials live in the OS credential store
The system SHALL store solidtime credentials (PostgreSQL password, API personal token, OAuth access/refresh tokens) in the operating system's credential store, keyed per credential, and SHALL NOT store them in the application database. Non-secret connection settings (endpoint, client ID, organization, token expiry) remain in application settings.

#### Scenario: Saving credentials
- **WHEN** the user saves solidtime settings after entering or changing a password, API token, or signing in with OAuth
- **THEN** the credential is written to the OS credential store and the application database keeps no copy

#### Scenario: Loading credentials
- **WHEN** the app reads settings to connect, test a connection, or refresh a token
- **THEN** credentials come from the OS credential store and the connection works as before

#### Scenario: Legacy plaintext is migrated
- **WHEN** the app reads settings whose database still holds a credential in plaintext and the OS store has no entry for it
- **THEN** the value is copied into the OS credential store and cleared from the database

#### Scenario: Credential store failure
- **WHEN** a save cannot write to the OS credential store
- **THEN** the save is refused with an error message and no plaintext copy is written to the database
