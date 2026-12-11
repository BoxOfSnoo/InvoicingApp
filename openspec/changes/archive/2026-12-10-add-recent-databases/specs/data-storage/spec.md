# Spec Delta

## ADDED Requirements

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
