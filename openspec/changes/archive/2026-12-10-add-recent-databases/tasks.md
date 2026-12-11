# Tasks

## 1. Persist the recent list in DatabaseConfig

- [x] 1.1 Extend `DatabaseConfig` (`src/InvoicingApp.Core/DatabaseConfig.cs`): `Save` writes a `RecentDatabases` array (prepend path, drop duplicates, trim to 5) alongside `DatabasePath`; add `LoadRecent()` returning the stored paths with missing files dropped. Verify with new tests in `tests/InvoicingApp.Tests/DatabaseSelectionTests.cs`: ordering after successive saves, duplicate moves to top, cap at 5, missing-file pruning, and a config.json without `RecentDatabases` loading as an empty list.
- [x] 1.2 Run `dotnet test tests/InvoicingApp.Tests` and confirm the new and existing DatabaseSelection tests pass.

## 2. Expose the list in SettingsViewModel

- [x] 2.1 Add `RecentDatabases` (`ObservableCollection<string>`) to `SettingsViewModel`, loaded from `DatabaseConfig.LoadRecent()` in the constructor; update it in `SwitchDatabase` (move/add at top, cap 5). Verify by inspection that `SwitchDatabase` remains the single write path used by Open/New Database.

## 3. Show and use the list in the Database tab

- [x] 3.1 In `src/InvoicingApp/Views/SettingsView.axaml`, add a "Recent databases" label and a `ListBox` bound to `RecentDatabases` below the Open/New Database buttons (full paths, trimmed with tooltip, max height ~120). Verify the tab renders with the list under the buttons.
- [x] 3.2 In `SettingsView.axaml.cs`, extract the validate → `SwitchDatabase` → `HotReload` flow from `OnOpenDatabase` into a shared helper and wire the ListBox double-tap to it (no-op when the entry is the active database; error status when the file cannot be opened). Verify by running the app: switch between two databases via the list and confirm data, ordering, and the error path for a deleted file.

## 4. Integration check

- [x] 4.1 Run `dotnet test` for the full suite and `dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64`; launch `builds/Debug/InvoicingApp.exe`, use two databases across a restart, and confirm the MRU list order persists and switching works.
