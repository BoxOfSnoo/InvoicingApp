# Tasks

## 1. Core model + totals

- [x] 1.1 Rework Core models: `TaxDefinition`, `Customer.TaxIds` + `Customer.PaymentTerms`, `Invoice.Taxes` (snapshot rows) replacing `TaxSnapshot`, delete `TaxTreatment`; update `InvoiceTotalsCalculator` to N-tax output (each on subtotal, 2dp AwayFromZero) and verify reworked `InvoiceTotalsCalculatorTests` pass
- [x] 1.2 Rework `InvoiceDocumentData` (per-tax lines with registration + customer payment terms), update TaxesCollectedReport to dynamic per-tax columns, and verify report + document-data tests pass

## 2. Data layer + migration

- [x] 2.1 Write migration 003 (taxes, customer_taxes, invoice_taxes, customers.payment_terms; convert existing treatments, invoice snapshots, profile registrations; drop old columns) and verify a migration test with seeded old-schema data passes (customers re-pointed, old finalized invoices render same totals)
- [x] 2.2 Add `ITaxRepository` + SQLite impl (GetAll/Add/Update/IsReferenced/Delete-throws-when-referenced), rework customer/invoice repos for tax ids and invoice_taxes; verify repository tests pass incl. tax delete refusal and snapshot immutability under tax rename/edit

## 3. UI

- [x] 3.1 Taxes tab in Settings (list + name/rate%/registration editor, add/edit/delete with refusal message); register TaxRepository + TaxesViewModel in DI; verify app builds and TaxesViewModel unit tests pass
- [x] 3.2 Customer form: tax checkboxes + payment terms combo (Due on receipt, Net 15/30/45/60); rework CustomerListViewModel for TaxIds/percent rates/PaymentTerms; verify VM tests pass
- [x] 3.3 Invoice editor: totals ItemsControl over N taxes; finalize/exports use calculator's new output; verify InvoiceListViewModel tests pass and app builds

## 4. Integration

- [x] 4.1 E2E test: old-schema DB migrates, customer with 2 taxes invoices correctly (subtotal-only, no compounding), finalize snapshots, tax rename leaves stored invoice unchanged, PDF/Excel contain per-tax lines; manual smoke of Taxes tab + customer form; `dotnet test` all green

## Workflow follow-up

- Archive the change when the user requests it.

## 5. Province-driven tax selection (added 2026-11-28)

- [x] 5.1 Migration 004 (taxes.province, customers.province, both TEXT NOT NULL DEFAULT ''); `TaxDefinition.Provinces` + `Customer.Province` in models; repo CRUD carries province columns; verify repo tests round-trip both
- [x] 5.2 Taxes tab: provinces field (comma-separated, e.g. "AB, MB"); customer form: province field; entering a province auto-checks taxes listing it (case-insensitive, blank customer province = no auto-change); manual checkbox edits preserved; TaxesViewModel + CustomerListViewModel tests green
- [x] 5.3 Full `dotnet test` green + format clean + republish

## 6. Profile-owned payment terms list (added 2026-11-28)

- [x] 6.1 Migration 005 (business_profile.payment_terms_list TEXT, drop payment_terms); `BusinessProfile.PaymentTermsList`; profile repo round-trip; `PaymentTermsText` falls back to first option
- [x] 6.2 Business Profile tab: multiline "Payment terms options (one per line; first is the default)"; customer form ComboBox reads the profile list (editable); blank customer terms fall back to first option; tests green
