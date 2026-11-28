# solidtime-integration Specification

## Purpose

Reads unbilled time entries live from the solidtime PostgreSQL database so they can become invoice lines; solidtime itself is never modified.

## Requirements
### Requirement: Configure solidtime connection
The system SHALL store a solidtime PostgreSQL connection (host, port, database, user, password) in application settings and SHALL allow testing it.

#### Scenario: Connection test fails
- **WHEN** the user tests a connection with a wrong password
- **THEN** the system reports the connection error without changing any data

### Requirement: Run configurable extraction query
The system SHALL ship with a default extraction script and SHALL allow the user to edit or replace it in settings. The system SHALL execute the script against the solidtime database and SHALL list the returned entries. The default script SHALL return, per unbilled entry (billable with empty tags): project name, date, quarter-hour-rounded hours, description, time spent, and the entry's billable rate.

#### Scenario: Pull unbilled entries
- **WHEN** the user runs the extraction and the script returns 12 unbilled entries
- **THEN** the app lists all 12 entries for selection

#### Scenario: Query error
- **WHEN** the configured script fails
- **THEN** the error is shown to the user and no entries are added

### Requirement: Selected entries become invoice lines
The system SHALL add user-selected entries as lines on a draft invoice, using the entry's hours as quantity, its description as line description, and the entry's billable rate as default unit price, falling back to the customer's rate when the entry carries none.

#### Scenario: Add entries to draft
- **WHEN** the user selects 3 entries totaling 11.5 hours — two carrying billable rate 85.00, one carrying none — for a customer with rate 90.00
- **THEN** lines totaling quantity 11.5 are added, unit price 85.00 on the rated entries and 90.00 on the unrated one, all editable

### Requirement: Solidtime is read-only
The system SHALL NOT write to the solidtime database; marking entries as invoiced remains a manual action in solidtime.

#### Scenario: No write-back on finalization
- **WHEN** an invoice containing solidtime entries is finalized
- **THEN** no update is made to the solidtime database
