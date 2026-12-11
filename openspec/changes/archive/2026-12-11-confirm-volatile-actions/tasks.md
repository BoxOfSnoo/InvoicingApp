# Tasks

## 1. Shared dialog + VM dirty tracking

- [x] 1.1 Add `ConfirmDialog` window + `ConfirmDialogViewModel` (Message; Kind = Confirm | SaveDiscardCancel; `ConfirmResult` Confirmed/Discarded/Cancelled; X maps to No/Cancel; buttons close the dialog with the result) following the PasteMappingDialog pattern; verify the app builds and the dialog shows CenterOwner via a temporary check is unnecessary — build only
- [x] 1.2 Add `_loadingEditor` + `_dirty`/`IsDirty` to `InvoiceListViewModel`: dirty set by NumberText/InvoiceDate/Notes/SelectedCustomer changes, line PropertyChanged, add/remove/move/import/promote/demote paths; cleared on load and successful Save; verify VM tests: edit each path → IsDirty true; load/save → false
- [x] 1.3 Add `_dirty`/`IsDirty` to `CustomerListViewModel` (set in each field OnChanged + tax-check toggle, suppressed by existing `_loadingCustomer`; cleared on load and successful Save); verify VM tests per field path
- [x] 1.4 Make both `Save()` methods return bool (true on success; command wrappers unchanged); verify VM tests: valid save true, validation failure false with StatusMessage set

## 2. View guards

- [x] 2.1 `InvoiceListView`: list `SelectedItem` → OneWay + `SelectionChanged` guard (dirty → Save/Discard/Cancel dialog; Save calls `vm.Save()`, on failure stays; `_suppressGuard` around programmatic selections); Delete + Mark paid buttons → Click handlers with Confirm dialog; verify build + delete refuses to execute when declined
- [x] 2.2 `CustomerListView`: same selection guard; New button + Delete → guarded Click handlers; verify build + declined delete leaves the customer
- [x] 2.3 `MainWindow`: sidebar selection → OneWay + guard across both editors (save whichever is dirty); `OnClosing` guard (Cancel cancels close, Save saves then closes, Discard closes); verify build + close with dirty invoice prompts and Cancel keeps the app open

## 3. Verification

- [x] 3.1 Full `dotnet test` green; publish Debug per AGENTS.md and relaunch; manual walk of every spec scenario (invoice + customer, module switch, app close, both confirm dialogs)
