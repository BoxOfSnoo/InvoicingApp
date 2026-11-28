# Tasks

## 1. Solution scaffold

- [x] 1.1 Create solution targeting .NET 10 with `src/InvoicingApp.Core`, `src/InvoicingApp.Data`, `src/InvoicingApp` (Avalonia 11.x), `tests/InvoicingApp.Tests`; add package refs (Avalonia, CommunityToolkit.Mvvm, Dapper, Microsoft.Data.Sqlite, Npgsql, QuestPDF, ClosedXML, CsvHelper, MS DI, xUnit) and verify `dotnet build` succeeds
- [x] 1.2 Bootstrap Avalonia app with DI (view-model registration, main window shell with nav to placeholder pages) and verify app launches showing shell

## 2. Data layer

- [x] 2.1 Domain models + repository interfaces in Core (BusinessProfile, Customer with TaxTreatment, Invoice, InvoiceLine, settings) and verify Core compiles with no Avalonia/QuestPDF references
- [x] 2.2 SQLite migration runner (`_schema_migrations` table, embedded scripts, transactional apply) with schema v1 (all tables) and verify a fresh run creates the schema, a second run applies nothing, and an integration test passes
- [x] 2.3 SQLite repository implementations (Dapper) and verify repository integration tests pass against a temp SQLite file (CRUD, referenced-customer delete refusal, draft deletion, finalize transaction numbering + tax/rate snapshot immutability, migration-on-startup data preservation)

## 3. Business profile & customers

- [x] 3.1 BusinessProfile view model + edit view (name, address, email, phone, payment terms) and verify VM unit tests pass (save, block finalize flag when name blank) and the view round-trips edits
- [x] 3.2 Customer list/edit view models + views (billing details, hourly rate, tax treatment HST or GST+PST) and verify VM unit tests pass (validation, deactivate, delete-refusal surfaced) and the views round-trip

## 4. Invoice management

- [x] 4.1 InvoiceTotalsCalculator in Core (line totals, subtotal, HST or GST+PST components, half-up 2-decimal rounding) and verify unit tests cover HST, GST+PST, empty invoice, and rounding edge cases
- [x] 4.2 Invoice list + edit view models and views (create draft for active customer, add/edit/remove lines, live totals) and verify VM unit tests with fake repositories pass plus the UI updates totals on line edit
- [x] 4.3 Finalize (sequential `InvoiceNNNNN` number from user-settable counter, collision refusal, tax-treatment snapshot, immutability), mark-paid, and delete-draft flows and verify repository tests cover numbering sequence + counter seeding/collision + snapshot (change customer tax profile post-finalization, stored invoice unchanged) and VM tests block edits/deletion on finalized invoices

## 5. Spreadsheet import

- [x] 5.1 Import service in Core: read .xlsx (ClosedXML) and .csv (CsvHelper), header-name mapping suggestions, per-row validation with collected errors and verify unit tests pass on both formats including a partially invalid sheet
- [x] 5.2 Import dialog (column mapping step, validation report, confirm) wired into draft invoice view and verify importing a sample sheet produces correct editable lines and rejected-row report

## 6. solidtime integration

- [x] 6.1 Settings storage for solidtime connection + extraction script (pre-filled with the user's existing script, incl. quarter-hour CEILING logic); connection test using read-only Npgsql session (`default_transaction_read_only=on`) and verify unit tests cover settings round-trip and a failed connection reports cleanly
- [x] 6.2 Solidtime entry picker (run script, list entries, select, add to draft; unit price from entry `billable_rate`, fallback to customer rate; suggested line description `"{task_date} – {description} ({time_spent})"`) and verify projection logic unit tests pass (script rows → entries → lines, incl. rate fallback) and a manual live test: tag a pulled entry in solidtime and confirm it disappears from the next pull

## 7. Exports

- [x] 7.1 QuestPDF invoice document (Community license set; business + customer + lines + tax totals + grand total) and verify exported PDF for a sample invoice matches on-screen totals (manual visual check + totals from shared calculator)
- [x] 7.2 ClosedXML .xlsx export mirroring the PDF data and verify the workbook opens with one row per line plus totals matching the calculator output
- [x] 7.3 File dialog service + export buttons with default filename `<invoice number>` and verify both exports write from the invoice view, including regeneration (re-export) of a previously finalized invoice

## 8. Integration checks

- [x] 8.1 End-to-end smoke: profile → customer (HST and GST+PST) → draft invoice → spreadsheet import → solidtime pick → finalize → PDF + Excel export → mark paid; verify full run works and `dotnet test` is green
- [x] 8.2 Settings: database file location display + backup (file copy) and verify backup produces a restorable copy

## Workflow follow-up

- Archive the change once implementation is complete and specs are satisfied.
