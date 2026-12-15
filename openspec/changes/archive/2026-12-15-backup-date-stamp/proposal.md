# Proposal

## Why

Database backups are suggested as `invoices-backup.db` with no date, so repeated backups are indistinguishable by name and easy to overwrite or lose track of. A date stamp in the suggested filename makes each backup self-identifying at a glance.

## What Changes

- The Backup Database save dialog suggests a filename containing the current date in ISO format: `invoices-backup-<yyyy-MM-dd>.db` (e.g. `invoices-backup-2026-12-15.db`).
- No other backup behavior changes; the user can still rename the file in the dialog.

## Capabilities

### New Capabilities
- `database-backup`: Consistent backup of the active database to a user-chosen file, including the date-stamped suggested filename. (Backup behavior exists in code but was previously uncovered by any spec; this change captures the date-stamp requirement.)

### Modified Capabilities

(none)

## Impact

- `src/InvoicingApp/Views/SettingsView.axaml.cs` — `SuggestedFileName` in `OnBackupDatabase` (one line).
- No data-layer, view-model, or test changes: `SqliteDatabase.BackupTo` and existing backup tests use explicit paths.
