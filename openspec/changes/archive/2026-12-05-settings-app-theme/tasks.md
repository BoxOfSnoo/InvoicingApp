# Tasks

Note: this change is retroactive — the implementation already exists in the working tree; tasks record it with verification evidence.

## 1. Data layer

- [x] 1.1 Add `Migrations/012_app_theme.sql` (`app_theme TEXT NOT NULL DEFAULT 'System'`) and extend `SqliteSettingsRepository` Get/Save — verified: `dotnet test` 256/256 including migration-count test updated to 12
- [x] 1.2 Add `AppSettings.AppTheme` and `AppSettings.AppThemes` options — verified: compiles; default `System`

## 2. Core view model

- [x] 2.1 Add `SettingsViewModel.AppTheme` with `AppThemeOptions`, load with `_loading` guard, immediate-persistence `OnAppThemeChanged` hook, and `ToAppSettings` mapping — verified: existing tests pass; hook bypasses `Validate()` per design

## 3. View and app layer

- [x] 3.1 Reorder Settings tabs (Database, Business Profile, Taxes, Numbering, Connections, Theme), rename Invoice tab to Theme, add application theme ComboBox — verified: build succeeds
- [x] 3.2 Wrap connection-mode field groups in theme-adaptive borders toggled by the radio selection — verified: build succeeds; user saw the result in the running app
- [x] 3.3 Add `App.ApplyAppTheme` and wire startup application plus live application from SettingsView — verified: build succeeds

## 4. Verification

- [x] 4.1 `dotnet test tests/InvoicingApp.Tests` — 256/256 pass
- [x] 4.2 `dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64` — `builds/Debug/InvoicingApp.exe` published
- [x] 4.3 Manual pass: tab order and Theme tab contents; Light/Dark/System switching applies live and survives restart; database switch adopts that database's theme; connection group borders toggle with the mode radio — verified by user in `builds/Debug/InvoicingApp.exe`

## Workflow follow-up

- Complete 4.3, then audit and archive the change.