# Proposal

## Why

The invoice and customer screens have a polished save button — a blue save icon with a text label, docked in a bottom toolbar — but every other save/commit button in the app is a plain text button inline in the form. The settings tabs (Business Profile, Taxes, Connections, Theme) and the dialogs (Confirm, Import, Paste mapping, solidtime picker) all use bare `Content="Save"`-style buttons. This inconsistency makes the app feel unfinished and forces the user to re-learn where and how to commit changes on each screen.

## What Changes

- Define one consistent treatment for save and primary/commit action buttons, matching the invoice/customer save button: a 16×16 icon + text label in a horizontal layout, blue (`#1976D2`) stroke that dims to gray while the button is disabled, anchored in a bottom action area.
- **Settings pages**: move each tab's save action into a bottom-docked toolbar (status message above it) with the consistent icon+color treatment, replacing the current inline plain button. Applies to the Business Profile, Taxes, Connections, and Theme tabs.
- **Dialogs**: give each dialog's primary/commit action button the consistent icon+color treatment, keeping it in the dialog's bottom action row: ConfirmDialog "Save", ImportDialog "Import", PasteMappingDialog "Paste", SolidtimePickerDialog "Add Selected".
- No behavior change: the same commands/click handlers fire and the same validation applies. This is a presentation and consistency change only. Secondary buttons (Delete, Test Connection, Cancel, Reload, etc.) are not restyled.

## Capabilities

### New Capabilities
- `save-button-style`: The consistent appearance and placement of save and primary/commit action buttons across settings pages and dialogs, matching the invoice/customer save button (icon, color, disabled-dimming, icon+label layout, bottom action area).

### Modified Capabilities
<!-- None. No existing requirement changes: the invoice/customer save buttons are the
     reference and stay as-is, and no existing spec constrains the styling or placement
     of the buttons being restyled. The settings-ui spec covers tab order/naming and
     connection-mode grouping, neither of which changes. -->

## Impact

- **UI (XAML)**: `src/InvoicingApp/Views/SettingsView.axaml`, `BusinessProfileView.axaml`, `TaxesView.axaml`, `ConfirmDialog.axaml`, `ImportDialog.axaml`, `PasteMappingDialog.axaml`, `SolidtimePickerDialog.axaml`.
- **Shared resources**: reuse the existing `IconSave` geometry, `GeometryStringConverter`, and `EnabledColorConverter` (or a shared style/control template) so the button markup is not duplicated seven ways.
- **No changes** to view models, commands, data model, or persistence.