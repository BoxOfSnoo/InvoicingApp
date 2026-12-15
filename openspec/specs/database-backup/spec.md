# database-backup Specification

## Purpose

Consistent backup of the active database to a user-chosen file, including how the backup save dialog names the file.

## Requirements

### Requirement: Date-stamped backup filename
When the user initiates a database backup, the save dialog SHALL suggest a filename containing the current date in ISO format: `invoices-backup-<yyyy-MM-dd>.db` (e.g. `invoices-backup-2026-12-15.db`). The suggestion SHALL NOT force the name: the user may rename or redirect the file, and the backup is written to the chosen path.

#### Scenario: Opening the backup dialog
- **WHEN** the user initiates a database backup from Settings
- **THEN** the save dialog suggests `invoices-backup-` followed by the current date as `yyyy-MM-dd` and the `.db` extension

#### Scenario: User renames the suggestion
- **WHEN** the user changes the suggested filename before confirming
- **THEN** the backup is written to the user's chosen name and path
