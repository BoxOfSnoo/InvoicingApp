# Proposal

## Why

The app hardcodes one database path (`%APPDATA%\InvoicingApp\invoices.db`). The developer wants to keep working data in the project root during development, choose which database file to open, and have the app remember the choice — plus utility groundwork (backup, provider migration) for when the switchable adapter architecture gets a second provider.

## What Changes

- **Configurable database location.** Settings page gets an "Open Database…" picker: any `.db` file can become the active database (a nonexistent file is created with schema on next open). A database that fails to open (corrupt/not SQLite) is rejected with an error and the previous database stays active.
- **Last opened is the default.** The chosen path is stored outside any database (small JSON config in `%APPDATA%\InvoicingApp\config.json`) and used at every startup. Before any choice, the default is `invoices.db` in the launch working directory (project root in dev).
- **Switch applies on restart.** After picking a new database the app offers to relaunch itself, so all singletons rebuild against the new file. The active path is always visible in Settings.
- **Migration groundwork (no new provider).** The adapter seam stays explicit: all SQLite-specific code remains in `SqliteDatabase` + the four `Sqlite*Repository` classes; a future provider adds parallel implementations behind the same interfaces. Cross-provider migration is a data dump/restore through the repository interfaces — deferred until a second provider exists. Backup (file copy) already ships in Settings and covers SQLite→SQLite moves today.

## Capabilities

### New Capabilities
- None.

### Modified Capabilities
- `data-storage`: adds database selection (open/choose file, remembered across launches, default in launch directory) on top of the existing SQLite single-file storage.

## Impact

- `src/InvoicingApp.App`-level: `AppServices` resolves the DB path from the new config instead of the hardcoded `%APPDATA%` path; `SettingsViewModel`/`SettingsView` gain the "Open Database…" action and restart prompt.
- New small Core class for last-opened config (load/save JSON, default path).
- No schema changes; existing migrations run unchanged against whatever file is opened.
- No new dependencies.
