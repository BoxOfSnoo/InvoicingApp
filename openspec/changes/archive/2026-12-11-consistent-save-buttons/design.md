# Design

## Context

The invoice and customer screens already implement the target treatment: a save button with a 16×16 icon + text label, blue (`#1976D2`) stroke that dims to gray when disabled, anchored in a bottom-docked toolbar above which the status message sits. See `InvoiceListView.axaml` (lines 55–65) and `CustomerListView.axaml` (lines 39–49).

The settings tabs and dialogs currently use plain `Content="..."` buttons inline in the form. Two converters already exist and are reused by the reference buttons: `GeometryStringConverter` (string → `Geometry`) and `EnabledColorConverter` (true → parameter color, false → gray `#9E9E9E`). The `IconSave` geometry (`M12 3v12M7 10l5 5 5-5M5 20h14`) is currently defined per-view. See proposal.md for motivation.

## Goals / Non-Goals

**Goals:**
- Every save / primary-commit button on the settings pages and dialogs renders with the invoice/customer treatment: icon + label, blue stroke, gray dimming when disabled, bottom-anchored.
- One shared definition of the icon geometry and converters so the look cannot drift between screens.

**Non-Goals:**
- No change to the invoice/customer save buttons themselves (they are the reference).
- No restyling of secondary buttons (Cancel, Discard, Delete, Test Connection, Reload, Yes, No, Backup/Open/New, Set, Sign In).
- No behavior, command, validation, or view-model changes — presentation only.

## Decisions

### 1. Shared resources live at application level
Define `IconSave` (geometry string), `GeometryStringConverter`, and `EnabledColorConverter` once in `App.axaml` and reference them from the restyled buttons.
- **Why:** seven buttons across seven files would otherwise each redeclare the same resources; a single definition keeps icon/color consistent and prevents drift.
- **Alternative considered:** per-view resource blocks (the current invoice/customer pattern). Rejected — excessive duplication across seven new sites.
- **Note:** invoice/customer keep their existing local definitions and are left untouched (they are the reference); local resources shadow the app-level ones harmlessly. Migrating them onto the app-level resources is a recommended follow-up, not part of this change.

### 2. Icon+label content is repeated per button, not abstracted into a control
Each restyled button's content is the same `StackPanel` (horizontal, spacing 6) holding a `Path` (the save icon) + `TextBlock` (the label), matching the reference markup.
- **Why:** Avalonia has no clean way to share button *content* without a custom control or a `ControlTemplate` override; a template override risks losing the Fluent button chrome. Repeating ~6 lines of explicit XAML matches the codebase's existing pattern and stays readable.
- **Alternative considered:** a `SaveButton` control or a styled `ControlTemplate`. Rejected as a new abstraction the codebase does not have, for marginal gain.

### 3. Settings tabs are restructured to a bottom-docked action toolbar
Each settings tab that persists changes becomes a `DockPanel`: the fields fill the space (in a `ScrollViewer` where content can overflow), and a bottom-docked `StackPanel` holds the status message above the save button — mirroring the invoice/customer editor layout. This applies to the Connections and Theme tabs (inline in `SettingsView.axaml`) and, inside their own files, to `BusinessProfileView.axaml` and the editor column of `TaxesView.axaml`.
- **Why:** the user asked for consistent *location on the form*; the reference location is a bottom toolbar, not an inline button.
- **Alternative considered:** restyle the button in place without moving it. Rejected — the user explicitly chose the bottom-toolbar option.

### 4. Dialogs keep their bottom action row; only the primary button is restyled
Dialogs already place actions at the bottom. No structural change — the primary/commit button (Confirm "Save", Import "Import", Paste "Paste", Add Selected) gains the icon+color treatment; the rest of the row is unchanged.

### 5. All primary buttons use the same `IconSave` graphic
Import, Paste, and Add Selected use the save icon even though they are not literally "Save", because the user asked for the same graphic everywhere. The icon reads as "commit/bring in", which fits import/paste acceptably.

### 6. Disabled dimming follows the reference
Where a button has an enable condition (e.g. ImportDialog's `CanImport`), the icon stroke binds through `EnabledColorConverter` to that condition so it dims to gray when disabled. Always-enabled buttons (settings saves) keep a fixed `#1976D2` stroke, exactly as the customer save button does.

## Risks / Trade-offs

- **Settings tab restructure could disturb layout/scrolling** → mirror the invoice/customer `DockPanel` structure exactly and verify each tab renders and scrolls correctly.
- **Save icon on non-save buttons may read oddly** → accepted; the user explicitly requested one consistent graphic.
- **Two sources of truth for `IconSave` until invoice/customer are migrated** → harmless shadowing; flagged as a follow-up, not a blocker.
- **Dark theme** → the blue/gray colors are already proven on invoice/customer in both themes; reuse them unchanged.

## Migration Plan

Pure UI change; no data, schema, or persistence migration. Rollback is reverting the XAML edits.

## Open Questions

- Should invoice/customer be migrated onto the app-level resources (removing their local duplicates) in a follow-up? Deferrable; does not change the specs or the task breakdown.