# Tasks

## 1. History persistence (data layer)

- [x] 1.1 Add `src/InvoicingApp.Data/Migrations/016_invoice_history.sql` creating the `invoice_history` table per design.md (invoice_id FK with `ON DELETE CASCADE`, number, tags, retired_at); verified by `RepositoryTests` constructing `SqliteDatabase`, which applies pending migrations — a test querying the new table compiles and runs
- [x] 1.2 Add `InvoiceHistoryEntry` model (`Models.cs`) and `IInvoiceRepository.GetHistory(int invoiceId)`; make `SqliteInvoiceRepository.Reopen` insert the history row (number read before nulling, tags `invoiced,<number>,<invoice year>` per design decision 3, retired_at = today) inside its existing transaction; update `FakeInvoiceRepository` to match the interface; verified by new `RepositoryTests`: reopen records number/tags/date, history survives a fresh repository instance over the same db file, two finalize→reopen cycles accumulate two entries, deleting the draft removes its history

## 2. ViewModel history note

- [x] 2.1 Load history for the selected invoice in `InvoiceListViewModel.OnSelectedInvoiceChanged` and expose `HistoryNote` (one line per retirement: number, date, tags) plus `HasHistory`; verified by new `InvoiceListViewModelTests`: after `ReopenInvoiceCommand` the note contains the retired number and tags, a never-reopened invoice has no note, and a VM rebuilt over the same fake repository still shows the note

## 3. Invoice screen UI

- [x] 3.1 Route the Reopen button through the existing `ConfirmAsync` pattern: replace the direct `ReopenInvoiceCommand` binding in `InvoiceListView.axaml` with a Click handler `OnReopenInvoice` in `InvoiceListView.axaml.cs` whose message names the selected invoice's number and states it will be retired and never reused; verified by build plus manual check in the running app — declining or closing leaves the invoice finalized, confirming reopens it
- [x] 3.2 Add the boxed history note to the bottom toolbar stack in `InvoiceListView.axaml`: shaded rounded `Border` (app boxed idiom) between the `StatusMessage` line and the button row, bound to `HasHistory`/`HistoryNote`; verified manually — note appears after a confirmed reopen, survives app restart, and is absent for invoices without history

## 4. Integration check

- [x] 4.1 Run the full test suite (`dotnet test`) — all tests green
- [x] 4.2 Publish per AGENTS.md (`dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64`) and walk the flow in `builds/Debug/InvoicingApp.exe`: finalize → reopen (dialog decline, then confirm) → boxed note visible → restart app → note still visible

## Workflow follow-up

- Archive the change after the project's review requirements are satisfied.
- Verify the archived result.
