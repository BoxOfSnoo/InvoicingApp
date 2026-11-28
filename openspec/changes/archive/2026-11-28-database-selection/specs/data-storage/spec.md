# Spec Delta

## Purpose

Extends data-storage with database selection: the user can choose which database file the app opens, the choice persists across launches, and a safe default applies before any choice.

## ADDED Requirements

### Requirement: Open a chosen database
The system SHALL let the user choose any file as the active database. A file that does not exist is created with the full schema on open; a file that is not a valid SQLite database is rejected with an error message and the previously active database remains unchanged.

#### Scenario: Open an existing database
- **WHEN** the user chooses an existing SQLite database file in Settings and confirms the restart
- **THEN** the app relaunches against that database and all its data is available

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
