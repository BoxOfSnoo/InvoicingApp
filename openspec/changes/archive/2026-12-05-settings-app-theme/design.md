# Design

## Context

See proposal.md — Why. Current state: Settings tabs were ordered Database, Numbering, Connections, Business Profile, Taxes, Invoice; the app theme was hardcoded to Light in `App.axaml`; the settings table stored one row of columns with no theme field. Avalonia 12.2, net10.0, no new dependencies allowed. `InvoicingApp.Core` has no Avalonia reference, so theme application must live in the app/view layer.

## Goals / Non-Goals

- Goals: tab restructure, persisted per-database app theme, grouped connection fields; keep `SaveCommand` validation semantics untouched.
- Non-Goals: custom theme colors/palettes beyond Light/Dark/System; per-window themes; re-theming the invoice PDF templates (invoice theme selector is unchanged).

## Decisions

- **3-option ComboBox, not ToggleSwitch**: Light/Dark/System is three states; a toggle only has two. Mirrors the existing `Themes` ListBox pattern via a VM-exposed static options array (`AppThemeOptions`).
- **Immediate persistence hook**: `OnAppThemeChanged` does a fresh `_repository.Get()` → set `AppTheme` → `Save()`, bypassing `Validate()` (which blocks on Port/API-endpoint checks unrelated to theme). A `_loading` flag suppresses the hook during VM construction so load does not write.
- **Theme application in app layer**: `App.ApplyAppTheme(string)` maps "Light"/"Dark"/else → `ThemeVariant.Light/Dark/Default`; called at startup in `OnFrameworkInitializationCompleted` and from `SettingsView` on DataContext change and `AppTheme` property change. `ThemeVariant.Default` makes System follow the OS. Core stays Avalonia-free.
- **Migration `012_app_theme.sql`**: `ALTER TABLE settings ADD COLUMN app_theme TEXT NOT NULL DEFAULT 'System'` — existing databases pick up the column with a safe default; repository Get/Save extended accordingly.
- **Border brush**: `ControlStrokeColorDefaultBrush` (theme-adaptive) for the connection group borders so they render correctly in dark mode.

## Risks / Trade-offs

- [Dark mode untested against custom brushes] → user verifies visually; fix follow-ups if any control looks off.
- [Hook writes on every change] → single-row UPDATE, negligible; guard prevents load-time writes.

## Migration Plan

Apply via existing `MigrationRunner` on next app start; rollback = delete column (no data depends on it).