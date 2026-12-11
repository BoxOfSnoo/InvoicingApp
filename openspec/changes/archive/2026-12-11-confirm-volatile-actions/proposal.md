# Proposal

## Why

Destructive actions (delete invoice, delete customer, mark invoice paid) execute immediately on click, and switching selection, module, or closing the app silently discards unsaved edits. Both lose user work or state with no chance to reconsider.

## What Changes

- Delete invoice, delete customer, and mark invoice paid ask for confirmation before executing; refusing (or closing the dialog) does nothing.
- The invoice editor tracks unsaved edits. Selecting another invoice, creating a new draft, switching to another module, or closing the app with unsaved edits prompts Save / Discard / Cancel. Save persists and proceeds; Discard proceeds without saving; Cancel stays.
- The customer editor gets the same guard: selecting another customer, starting a new customer, switching modules, or closing the app with unsaved edits prompts Save / Discard / Cancel.
- One shared confirmation dialog window follows the existing modal dialog pattern (`ShowDialog` on the owner window).

## Capabilities

### New Capabilities
- `unsaved-changes-guard`: Leaving (or closing the app from) either editor with unsaved edits prompts Save / Discard / Cancel before the change is applied.

### Modified Capabilities
- `invoice-management`: "Mark invoice paid" and "Drafts can be deleted" gain confirmation-before-execution clauses.
- `customer-management`: "Maintain customer billing details" gains a confirmation-before-delete clause.

## Impact

- `InvoiceListViewModel` (dirty tracking, guard hooks), `CustomerListViewModel` (dirty tracking, guard hooks), `MainWindowViewModel`/`MainWindow.axaml.cs` (nav + close interception).
- New `ConfirmDialog` window + view-model following the existing dialog pattern (`PasteMappingDialog` style, `ShowDialog<T>(owner)`).
- `InvoiceListView.axaml(.cs)` / `CustomerListView.axaml(.cs)`: Delete / Mark paid routed through confirmation; selection-change interception.
- No repository, database, or export changes.
