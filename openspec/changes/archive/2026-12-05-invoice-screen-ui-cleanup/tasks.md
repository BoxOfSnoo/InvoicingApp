# Tasks

## 1. Import dropdown

- [x] Replace the three import buttons (Import Spreadsheet / Paste Lines / Pull from solidtime) in the "Lines" row of `src/InvoicingApp/Views/InvoiceListView.axaml` with a single `DropDownButton` + `MenuFlyout` on the right side of the row; menu items invoke the existing handlers unchanged and stay disabled when `!IsDraft`
- [x] Verify each menu item runs its former flow (spreadsheet file picker, paste flow, solidtime picker) — menu items invoke the original `OnImportSpreadsheet` / `OnPasteLines` / solidtime handlers unchanged (code inspection)

## 2. Keyboard paste

- [x] Extract the body of `OnPasteLines` in `src/InvoicingApp/Views/InvoiceListView.axaml.cs` into a `PasteFromClipboardAsync()` method used by the menu item
- [x] Add a `KeyBinding` (`Ctrl+V` / `Cmd+V`) on the `InvoiceListView` root that calls `PasteFromClipboardAsync()`, ignoring the gesture when the focused element is a `TextBoxBase` and when the selected invoice is not a draft (show the "paste requires a draft" message) — implemented as a `KeyDown` handler on the view root (design.md's equivalent); `TextBox` guard per Avalonia 12 (no `TextBoxBase`); non-draft message comes from `PasteLinesCommand`
- [x] Confirm `PasteMappingDialog` still opens when `vm.PendingPaste` is set, via both menu item and shortcut — both paths share `PasteFromClipboardAsync()`

## 3. Add area below lines

- [x] Remove the "Add Line / Add Note / Add Subtotal" text buttons from `InvoiceListView.axaml`
- [x] Add the default add area below the `ItemsControl`: shaded rounded rectangle with dotted-border overlay (`Rectangle` + `StrokeDashArray`), click → `AddLineCommand`, inactive when `!IsDraft`
- [x] Add the hover state: three bordered rounded-rectangle icon buttons (line / note / subtotal) bound to `AddLineCommand` / `AddNoteCommand` / `AddSubtotalCommand`; hover state also activates on keyboard focus of any section
- [x] Define the three SVG path-data strings as view resources and render with the existing `GeometryStringConverter` + `Path` pattern

## 4. Verification

- [x] Run `dotnet test tests/InvoicingApp.Tests` — `InvoiceListViewModelTests`, `ClipboardPasteTests` pass unchanged (256/256)
- [x] Build with `dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64`; run `builds/Debug/InvoicingApp.exe` — published to `builds/Debug/InvoicingApp.exe`
- [x] Manual pass: dropdown on draft/finalized invoices; Ctrl+V pastes rows and opens mapping picker; Ctrl+V inside a text field pastes into the field only; add area click adds line, hover shows three icon sections; totals recompute for all three line types — reviewed by user on the running app