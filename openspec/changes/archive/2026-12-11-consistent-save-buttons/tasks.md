# Tasks

## 1. Shared resources

- [x] 1.1 Add the `IconSave` geometry string (`M12 3v12M7 10l5 5 5-5M5 20h14`) plus `GeometryStringConverter` and `EnabledColorConverter` instances to `App.axaml` application resources so every restyled button can reference one definition; verify the solution builds and the resources are resolvable app-wide.

## 2. Settings pages

- [x] 2.1 Restructure `BusinessProfileView.axaml` into a `DockPanel` with a bottom-docked toolbar (status message above a styled Save button) and remove the inline Save; verify the build and that Save renders at the bottom with the blue save icon + label.
- [x] 2.2 Restructure the `TaxesView.axaml` editor column into a bottom-docked toolbar with a styled Save button, leaving Delete as a plain secondary button; verify the build and the bottom placement.
- [x] 2.3 Restructure the `SettingsView.axaml` Connections and Theme tabs into bottom-docked toolbars with styled Save / "Save Theme" buttons; verify the build and the bottom placement on both tabs.

## 3. Dialogs

- [x] 3.1 Restyle the `ConfirmDialog.axaml` Save button with the save icon + blue color; verify the build and that it renders with the icon.
- [x] 3.2 Restyle the `ImportDialog.axaml` Import button with the save icon + blue color, dimming to gray while `CanImport` is false; verify the build and the disabled-dimming behavior.
- [x] 3.3 Restyle the `PasteMappingDialog.axaml` Paste button with the save icon + blue color; verify the build.
- [x] 3.4 Restyle the `SolidtimePickerDialog.axaml` "Add Selected" button with the save icon + blue color; verify the build.

## 4. Integration check

- [x] 4.1 Publish the app per AGENTS.md (`dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64`) and visually confirm every restyled button matches the invoice/customer save button (icon, blue color, bottom placement), and that no plain inline save button remains on any settings tab or dialog.

## Workflow follow-up

- Archive the change once the review requirements are satisfied.
- Optional follow-up (deferred open question): migrate the invoice/customer views onto the app-level `IconSave`/converter resources and drop their local duplicates.