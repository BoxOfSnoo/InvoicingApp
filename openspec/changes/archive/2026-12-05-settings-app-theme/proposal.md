# Proposal

## Why

The Settings screen grouped tabs in an order that did not match the way users work through it, and its last tab was named "Invoice" even though it is about appearance. There was no way to switch the application UI theme (light/dark), and the two mutually exclusive connection modes (PostgreSQL direct vs solidtime API) showed their fields without any visual grouping, making it unclear which fields belong to which mode.

## What Changes

- Reorder the Settings tabs to: Database, Business Profile, Taxes, Numbering, Connections, Theme. Rename the old "Invoice" tab to "Theme".
- Add an application theme selector to the Theme tab: Light, Dark, or System (follow the OS). The choice persists per database and is applied at startup and immediately on change, including when the active database is switched.
- Wrap the connection-mode field groups in the Connections tab in rounded borders that toggle with the PostgreSQL / solidtime API radio selection.

Note: this change documents behavior already implemented and verified in the working tree; the proposal records it for the spec history.

## Capabilities

### New Capabilities
- `settings-ui`: Structure of the Settings screen — tab order and naming, and the grouped, mode-toggled field borders in the Connections tab.
- `app-theme`: Application-wide UI theme — the Light/Dark/System selector, its persistence in the settings row, and when the theme is applied (startup, live change, database switch).

### Modified Capabilities

None. `data-storage` and `tax-management` mention Settings only incidentally; their requirements are unchanged.

## Impact

- `src/InvoicingApp/Views/SettingsView.axaml` + `.axaml.cs`: tab order/rename, theme selector, connection group borders, theme application wiring.
- `src/InvoicingApp.Core/ViewModels/SettingsViewModel.cs`: `AppTheme` property with immediate-persistence hook (guarded during load).
- `src/InvoicingApp.Core/Models.cs`: `AppSettings.AppTheme` + `AppThemes` options.
- `src/InvoicingApp.Data`: `Migrations/012_app_theme.sql` (new `app_theme` column, default `System`), `SqliteSettingsRepository` Get/Save.
- `src/InvoicingApp/App.axaml.cs`: `ApplyAppTheme` shared by startup and the settings switch.
- No new dependencies; existing tests must keep passing (256/256).