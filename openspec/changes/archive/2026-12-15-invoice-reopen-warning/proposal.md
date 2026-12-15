# Proposal

## Why

Reopening a finalized invoice burns its number: the number is retired and never reused, and any solidtime entries tagged with it keep those tags. The only signal today is a transient orange-red status line that vanishes on the next action and is gone entirely after a reload — the user cannot tell afterwards which number was burned, when, or which tags remain on the time entries.

## What Changes

- Reopening asks for confirmation through the shared `ConfirmDialog` (Yes/No), naming the number that will be retired; declining or closing the dialog changes nothing. This matches the existing confirm-before pattern for mark-paid and delete.
- Reopening records the retired number — plus the solidtime tag set finalization applies to it (`invoiced`, the number, the invoice year) — in a new `invoice_history` table (migration 016). Rows cascade-delete with the invoice; an invoice reopened repeatedly accumulates one row per retired number.
- The invoice screen shows a persistent boxed note directly above the bottom action buttons whenever the selected invoice has history: each retired number with its retirement date and the tags left on solidtime entries. The note survives reloads and is not tied to the moment of reopening.
- No change to finalization, the number counter, exports, or the existing status message.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `invoice-management`: "Finalized invoices are locked but reopenable" gains a confirmation-before-reopen clause; new requirement: reopening records the retired number and its tags in invoice history.
- `invoice-editor-ui`: new requirement: a persistent boxed invoice-history note above the bottom action buttons for any selected invoice with history.

## Impact

- `src/InvoicingApp.Data/Migrations/016_invoice_history.sql` (new table); `Repositories.cs` (`Reopen` records history; new `GetHistory`); `IInvoiceRepository`; `FakeInvoiceRepository`.
- `InvoiceListViewModel`: history loaded with the selected invoice; `HistoryNote` / `HasHistory` for the view.
- `InvoiceListView.axaml(.cs)`: Reopen button routed through `ConfirmAsync` like Mark paid / Delete; boxed note border in the bottom toolbar stack.
- Tests: `RepositoryTests`, `InvoiceListViewModelTests`.
- Assumptions: confirmation happens before reopening (consistent with the app's other destructive actions); the recorded tags are the tag set finalization applies — whether tagging actually succeeded in solidtime is not tracked locally and stays out of scope.
