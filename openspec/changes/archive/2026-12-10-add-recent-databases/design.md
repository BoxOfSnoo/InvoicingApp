# Design

## Context

See proposal.md - Why. The active-database pointer already lives in `%AppData%/InvoicingApp/config.json` via `DatabaseConfig` (read before any database opens). `SettingsViewModel.SwitchDatabase(path)` is the single choke point every switch goes through (Open Database, New Database, and later the MRU list), and `SettingsView.axaml.cs` already owns the validate-then-switch-then-`HotReload` flow. The Database tab is a `StackPanel` with the buttons at lines 12-16 of `SettingsView.axaml`.

## Goals / Non-Goals

**Goals:**
- Persist and display up to 5 recent database files, most recent first.
- One-click (double-click) switching with the same validation as Open Database.

**Non-Goals:**
- No pinning, renaming, or manual removal of entries.
- No startup write to seed the list: it fills as the user switches. On a fresh install the list is simply empty until the first switch.
- No highlight of the active entry; the "Active database" text above already shows it.

## Decisions

1. **Store the MRU in the existing `config.json`** as a `RecentDatabases` string array next to `DatabasePath`. Alternative considered: a separate file or a table inside each database — rejected; the pointer file is already the provider-free, pre-open storage for database choices, and a table would be unreadable before a database is open. Old config files without the field parse as an empty list (backward compatible).
2. **`DatabaseConfig.Save(path)` updates pointer and MRU in one write**: prepend the path, drop duplicates, trim to 5. New `LoadRecent()` reads the array and drops entries whose file no longer exists (pruning at read keeps the stored file from accumulating dead paths without a write path). Alternative: a separate `AddRecent` method — rejected; `Save` is only ever called from `SwitchDatabase`, so folding the MRU update in keeps one write and one call site.
3. **`SettingsViewModel` exposes `RecentDatabases` as an `ObservableCollection<string>`** loaded from `LoadRecent()` in the constructor; `SwitchDatabase` also updates the collection so the list is correct before the hot reload rebuilds the view. Full paths are shown (with trimming + tooltip in the UI) because two recent databases can share a file name.
4. **Double-click opens an entry**, reusing the existing validate → `SwitchDatabase` → `HotReload` flow from `OnOpenDatabase` (extracted into a shared helper). Single click only selects. Alternative: single-click switch — rejected; it fires during scroll/drag and on the already-active entry. Activating the entry that is already active does nothing.
5. **Tests extend `DatabaseSelectionTests`** (existing `DatabaseConfig` test class): ordering, dedupe-move-to-top, 5-entry cap, pruning of missing files, and old-config compatibility. The UI interaction itself is not unit-tested, consistent with the rest of the view layer.

## Risks / Trade-offs

- [Pruning at read hides a file that is temporarily unavailable (e.g. network drive)] → entries are only dropped from the *displayed* list when the file is missing at load; the stored array keeps them until the next `Save` rewrites it. Acceptable for a local-file app.
- [config.json written on every switch] → same behavior as today's pointer save; no new risk.
- [Hot reload replaces the Settings view after a switch] → the new `SettingsViewModel` reloads the list from config, so the MRU is correct after the reload; no stale-state handling needed.
