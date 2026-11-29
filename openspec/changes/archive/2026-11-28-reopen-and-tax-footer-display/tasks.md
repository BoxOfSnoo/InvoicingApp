# Tasks

## 1. Reopen finalized invoice

- [x] 1.1 Add `Reopen(int id)` to `SqliteInvoiceRepository` (guard finalized, clear number + tax snapshot, transactional) and verify a repository test covering reopen, paid-refusal, and re-finalize numbering passes
- [x] 1.2 Add `ReopenInvoice` command + `CanReopen` to `InvoiceListViewModel` with ReloadAndReselect and a status message naming the released number, and verify view-model tests for reopen and paid-refusal pass
- [x] 1.3 Add the Reopen button to `InvoiceListView.axaml` (visible when `CanReopen`) and verify the app builds

## 2. Tax labels with percentage on screen

- [x] 2.1 Add computed `Label` to `InvoiceTax` (name + percentage, e.g. "HST (13%)") and bind the on-screen totals panel name column to it; verify by building and eyeballing the totals panel on a draft with taxes

## 3. Export footers

- [x] 3.1 Change `InvoiceDocumentData.TaxLabel` to name + percentage (drop registration) and add `RegistrationLines`; verify a unit test asserting the label format passes
- [x] 3.2 PDF: append registration lines to `FooterNotes` (themes 1–4) and the theme-5 boxed footer; verify all theme smoke tests pass
- [x] 3.3 Excel: tax label comes from the updated `TaxLabel`; add registration row(s) below the grand total; verify `InvoiceExcelReportTests` cover label and registration placement and pass

## 4. Integration

- [x] 4.1 Full suite green; republish Debug + Release exes and confirm each build folder holds only InvoicingApp.exe
