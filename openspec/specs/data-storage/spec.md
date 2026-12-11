# data-storage Specification

## Purpose

Persists all application data through a database-adapter interface so the storage provider can be swapped without changing UI or domain logic; SQLite is the v1 provider.

## Requirements
### Requirement: SQLite storage without external services
The system SHALL store all application data (business profile, customers, invoices, settings) in a single SQLite database file requiring no installed server — except solidtime credentials, which SHALL be persisted in the OS credential store, not the database.

#### Scenario: Fresh start
- **WHEN** the app starts with no database file present
- **THEN** it creates the database and schema automatically

#### Scenario: Settings row holds no secrets
- **WHEN** settings are saved with solidtime credentials entered
- **THEN** the settings row stores non-secret fields only; the password and token columns remain empty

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

### Requirement: Open a chosen database
The system SHALL let the user choose any file as the active database. A file that does not exist is created with the full schema on open; a file that is not a valid SQLite database is rejected with an error message and the previously active database remains unchanged.

#### Scenario: Open an existing database
- **WHEN** the user chooses an existing SQLite database file in Settings
- **THEN** the app switches to that database immediately (without restarting) and all its data is available

#### Scenario: Open a new file
- **WHEN** the user types or saves a path whose file does not exist yet
- **THEN** the app creates the database with the current schema and opens it

#### Scenario: Reject a non-database file
- **WHEN** the user chooses a file that cannot be opened as SQLite (corrupt or foreign format)
- **THEN** an error is shown, the choice is discarded, and the active database is unchanged

### Requirement: Last opened database is the default
The system SHALL remember the last opened database path outside of any database and SHALL open it at startup. Before the user has ever chosen a database, the default SHALL be `invoices.db` in the app's launch working directory.

#### Scenario: Restart after choosing
- **WHEN** the app starts after the user chose a database in a previous session
- **THEN** that database opens without any prompt

#### Scenario: First run
- **WHEN** the app starts and no database has ever been chosen
- **THEN** it opens (creating if needed) `invoices.db` in the launch working directory

### Requirement: Active database visible in Settings
The system SHALL show the active database path on the Settings page at all times.

#### Scenario: Check which database is open
- **WHEN** the user opens Settings
- **THEN** the path of the currently active database file is displayed

### Requirement: Credentials are not persisted in the database
The system SHALL NOT write solidtime credentials (connection password, API personal token, OAuth access/refresh tokens) to the application database. The system SHALL NOT write any other user secret to the database.

#### Scenario: Save with credentials entered
- **WHEN** the user saves settings with a new solidtime password or API token
- **THEN** the value is written to the OS credential store and the corresponding database column stays empty

### Requirement: Recent databases list
The system SHALL keep a list of the most recently used database files, most recent first, holding at most 5 entries. The list SHALL be persisted outside of any database (alongside the active-database pointer) and SHALL be shown in the Settings Database tab below the database buttons. Recording a database as used SHALL move it to the top of the list and remove any later duplicate of it.

#### Scenario: Switching records the database
- **WHEN** the user opens, creates, or switches to a database
- **THEN** that database appears at the top of the recent list

#### Scenario: List is capped at five
- **WHEN** more than 5 distinct databases have been used
- **THEN** only the 5 most recent remain in the list

#### Scenario: Duplicate moves to top
- **WHEN** the user switches to a database that is already in the list
- **THEN** it moves to the top of the list instead of appearing twice

#### Scenario: List survives restarts
- **WHEN** the app restarts after databases were used in a previous session
- **THEN** the recent list shows the same databases in the same order

#### Scenario: Missing file is dropped
- **WHEN** the recent list is shown and a recorded database file no longer exists
- **THEN** that entry is not shown

### Requirement: Switching from the recent list
The system SHALL let the user switch to any database in the recent list, applying the same validation as opening a database: a file that cannot be opened is rejected with an error message and the active database remains unchanged.

#### Scenario: Open from the list
- **WHEN** the user activates an entry in the recent list
- **THEN** the app switches to that database immediately (without restarting) and all its data is available

#### Scenario: Recent entry no longer opens
- **WHEN** the user activates a recent entry whose file was moved or corrupted
- **THEN** an error is shown, the choice is discarded, and the active database is unchanged
