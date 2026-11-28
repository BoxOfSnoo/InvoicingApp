# Spec Delta

## Purpose

Persists all application data through a database-adapter interface so the storage provider can be swapped without changing UI or domain logic; SQLite is the v1 provider.

## ADDED Requirements

### Requirement: SQLite storage without external services
The system SHALL store all application data (business profile, customers, invoices, settings) in a single SQLite database file requiring no installed server.

#### Scenario: Fresh start
- **WHEN** the app starts with no database file present
- **THEN** it creates the database and schema automatically

### Requirement: Schema migrations on startup
The system SHALL apply pending schema migrations automatically on startup and SHALL NOT corrupt existing data from earlier versions.

#### Scenario: Upgrade app version
- **WHEN** the app starts against a database created by an older app version
- **THEN** pending migrations run in order and existing invoices remain intact

### Requirement: Swappable provider behind one interface
All data access SHALL go through a provider-independent repository interface; SQLite is the only v1 implementation, and a future provider (PostgreSQL, MS-SQL, MySQL) SHALL be addable without changes to views or view models.

#### Scenario: Same behavior, one provider
- **WHEN** the app runs with the SQLite provider
- **THEN** all invoice, customer, and profile operations behave identically to any other provider's contract, verified by repository tests run against SQLite
