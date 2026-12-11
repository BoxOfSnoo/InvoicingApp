# Design

## Context

See proposal.md — destructive clicks execute immediately and leaving editors (selection change, module switch, app close) silently drops edits. House dialog pattern: a modal `Window` subclass with `WindowStartupLocation="CenterOwner"` shown via `await dialog.ShowDialog<T>(owner)` from view code-behind (PasteMappingDialog, ImportDialog, SolidtimePickerDialog). `MainWindow.OnClosing` already exists (window-state persistence). View models have no dialog access — views own dialogs in this codebase.

## Goals / Non-Goals

**Goals:**
- One shared confirmation dialog for both yes/no confirmation and Save/Discard/Cancel prompts.
- Dirty tracking in both editor VMs; views intercept selection/nav/close and consult it.

**Non-Goals:**
- No repository/DB changes; no dirty state on Taxes/Settings/Reports (no volatile state there).
- No "unsaved" indicator in the UI; the prompt is the only surface.
- Finalize/Reopen keep their existing guards (status gates + finalize collision warning) — no extra confirm.

## Decisions

- **One `ConfirmDialog` window, two variants.** `ConfirmDialogViewModel(Message, Kind)` with `Kind = Confirm` (Yes/No; X = No) and `Kind = SaveDiscardCancel` (X = Cancel). Result enum `ConfirmResult { Confirmed, Discarded, Cancelled }`. Confirm maps Confirmed/Cancelled; the guard maps Save/Discard/Cancel. One dialog beats three near-identical windows; matches the existing dialog pattern exactly.
- **Dirty = flag, not snapshots.** Both VMs get `private bool _dirty` + `public bool IsDirty`. Set in every editor mutation path (field OnChanged partials, line PropertyChanged/add/remove/move, tax checks); cleared on load and on successful Save. Loading suppresses via existing `_loadingCustomer` (customers) and a new `_loadingEditor` (invoices), mirroring the house `_hierarchyBusy` pattern. Snapshot-compare rejected: duplicated field lists, fragile with line hierarchies.
- **Views own the guard; ListBox selection goes through code-behind.** Invoice/customer list `SelectedItem` bindings become OneWay; `SelectionChanged` handlers hold the pending target, run the guard dialog, then set `vm.SelectedInvoice`/`vm.SelectedCustomer`. Same interception for the sidebar nav `SelectionChanged` (MainWindow) and `OnClosing` (cancel the close). Two-way binding is rejected because the guard must run *before* the VM property changes, or edits are already gone. Programmatic selections (post-delete, post-save reload) set a `_suppressGuard` flag.
- **Guard dialog semantics.** Save → call `vm.TrySave()`; if it fails (validation), stay on the editor. Discard → apply the pending target. Cancel → apply nothing. Both editor VMs share the flow; MainWindow's close/nav guard consults `invoices.IsDirty || customers.IsDirty` and saves whichever is dirty.
- **`Save()` returns bool.** Both VM `Save` methods currently return void; the guard needs success/failure. Implement as `public bool TrySave()` + `[RelayCommand] private void Save() => TrySave();` (the generator cannot wrap bool returns; `SaveCommand` binding unchanged). Views call `TrySave()` in the guard's Save path and stay put on false.
- **Delete / Mark paid confirmed in view code-behind.** Buttons lose their `Command` binding and gain `Click` handlers that show `ConfirmDialog` (Confirm variant, message naming the invoice/customer) and execute the existing VM command only on Confirmed. VM commands stay intact and unit-tested; only the entry point gains a dialog.

## Risks / Trade-offs

- [A new editor mutation path added later forgets `_dirty = true`] → convention: all line/field mutations already funnel through a handful of VM members; tests enumerate each path.
- [Selection-through-code-behind regresses a programmatic path (delete clears selection, save reloads)] → `_suppressGuard` flag set around every programmatic assignment; manual walk covers delete/save/reselect.
- [Guard fires while a dialog is already open] → dialogs are modal (`ShowDialog`), so a second trigger cannot start; no reentrancy guard needed.
- [Save on guard-Save saves stale editor state] → the guard runs before the VM selection changes, so the VM still points at the edited invoice/customer; no staleness window.

## Migration Plan

Pure UI/VM change; single build. No data or settings migration.
