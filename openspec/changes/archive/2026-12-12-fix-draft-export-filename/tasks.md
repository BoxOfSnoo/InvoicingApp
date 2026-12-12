# Tasks

## 1. Suggested export filename rule

- [x] 1.1 Add `SuggestedExportFileName(string extension)` to `InvoiceListViewModel` (draft → `Invoice{stored number, or _invoiceRepository.SuggestedInvoiceNumber() when blank}-draft`; otherwise the invoice's full number; empty when nothing is selected). Add unit tests in `tests/InvoicingApp.Tests/InvoiceListViewModelTests.cs` covering: draft with preset number `00007` → `Invoice00007-draft.pdf`; blank draft with counter at 3 and a row id different from 3 → `Invoice00003-draft.pdf`; finalized invoice → `Invoice00042.pdf`; `xlsx` extension follows the same rule. Verify with `dotnet test`.
- [x] 1.2 Replace the inline suggested-name expression in `InvoiceListView.ExportAsync` (`src/InvoicingApp/Views/InvoiceListView.axaml.cs`) with `vm.SuggestedExportFileName(extension)`. Verify: `dotnet test` passes and the solution builds clean.

## 2. Manual verification

- [x] 2.1 Publish per AGENTS.md (`dotnet publish src/InvoicingApp -c Debug --self-contained true -r win-x64`), run `builds/Debug/InvoicingApp.exe` against the test DB, and confirm the save dialog suggests `Invoice00007-draft.pdf` for the preset-number draft, `Invoice00003-draft.pdf` for the blank draft (watermark 00003), and `InvoiceNNNNN.pdf` for a finalized invoice, in both PDF and Excel export.

## Workflow follow-up

- Archive the change with the openspec-archive-change workflow once review is satisfied.