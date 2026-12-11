# Proposal

## Why

Switching between databases currently requires browsing the file system with "Open Database..." every time. Users who work with several invoice databases (e.g. per client or per year) have to remember where each file lives. A most-recently-used list makes switching a single click.

## What Changes

- The Database settings tab gains a "Recent databases" list below the Open/New Database buttons, showing up to 5 recently used database files, most recent first.
- Double-clicking an entry switches to that database (same validation and hot-reload behavior as "Open Database..."); entries whose file no longer exists are dropped from the list.
- The recent list is persisted outside any database (alongside the existing active-database pointer in `%AppData%/InvoicingApp/config.json`) so it survives restarts.
- Opening, creating, or switching to a database records it at the top of the list; duplicates move to the top instead of repeating.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `data-storage`: adds a requirement for a persisted most-recently-used list of database files (max 5, most recent first) that the user can switch between from Settings, extending the existing database-selection requirements.

## Impact

- `src/InvoicingApp.Core/DatabaseConfig.cs`: config.json gains a `RecentDatabases` array; `Save` updates it, new `LoadRecent` reads it.
- `src/InvoicingApp.Core/ViewModels/SettingsViewModel.cs`: exposes the recent list; `SwitchDatabase` updates it.
- `src/InvoicingApp/Views/SettingsView.axaml` + `.axaml.cs`: recent-databases list in the Database tab; double-click opens the chosen database.
- `tests/InvoicingApp.Tests/DatabaseSelectionTests.cs`: tests for MRU ordering, dedupe, 5-entry cap, and pruning of missing files.
- No breaking changes: existing config.json files without the new field keep working (list starts empty).
