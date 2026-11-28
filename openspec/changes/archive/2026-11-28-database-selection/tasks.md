# Tasks

- [x] 1.1 Core `DatabaseConfig`: Load/Save `%APPDATA%\InvoicingApp\config.json` (`DatabasePath`), `DefaultPath()` = launch-CWD `invoices.db`; unit tests (missing file → default, round-trip, corrupt JSON → default)
- [x] 1.2 `AppServices.Configure()` resolves path via `DatabaseConfig.Load()` (fallback default); pass active path to Settings VM as today
- [x] 2.1 Settings: "Open Database…" — pick file, validate by opening `SqliteDatabase(path)` (catch → error message, pointer unchanged), save pointer, offer relaunch (`Process.Start` + `Shutdown`); view + VM changes with tests for the validate/reject logic
- [x] 2.2 Integration: choosing a new empty path creates schema and works after relaunch (test-level: `DatabaseConfig` + `SqliteDatabase` on fresh path); manual smoke of open/restart/reject flows

## Workflow follow-up

- [x] Archive this change via `openspec archive "database-selection"` when the user requests it.
