# Proposal

## Why

The hard-coded HST / GST+PST tax treatment can't express real Canadian setups (GST + a provincial PST or QST, per-province HST), registration numbers are trapped in the business profile instead of per tax, and payment terms live only on the profile rather than per customer. A user-defined tax list fixes all three at once.

## What Changes

- **BREAKING (data model)**: Replace `TaxTreatment` (Hst | GstPst) with a user-maintained list of taxes — each tax has a name, rate, and registration number. Canadian model supported by convention: GST, PST/QST, HST as named taxes; HST declared once (harmonized rate includes GST).
- Customer records select one or many taxes (or none); taxes apply to the invoice subtotal only, never compounded.
- Customers get payment terms (default "Due on receipt", plus NET options), overriding the profile's default terms on invoices.
- New **Taxes** tab in Settings: list of taxes with rate + registration, add/edit/delete.
- Finalization snapshots each applied tax (name, rate, registration) — later tax edits never rewrite stored invoices.
- Existing data migrates: each distinct old HST/GST+PST treatment becomes seeded tax rows; existing invoice snapshots are converted so old finalized invoices render unchanged.
- Invoice totals, screen, PDF, Excel, and Taxes Collected report render one tax line per applied tax.
- Business profile loses the three registration fields (they move to taxes); keeps default payment terms.

## Capabilities

### New Capabilities
- `tax-management`: user-maintained tax list (name, rate, registration) with Settings Taxes tab CRUD.

### Modified Capabilities
- `customer-management`: per-customer tax treatment (exactly one of HST/GST+PST) becomes selection of zero or many taxes; customer payment terms added.
- `invoice-management`: totals follow the customer's selected taxes; finalization snapshots each applied tax.
- `business-profile`: tax registration numbers requirement removed (moves to tax-management).
- `invoice-export`: tax lines and registration numbers per applied tax on screen and exports.
- `report-export`: Taxes Collected report lists each tax with its amount per invoice.

## Impact

- `src/InvoicingApp.Core`: Models (TaxDefinition, Customer.TaxIds, Customer.PaymentTerms, Invoice snapshot type), InvoiceTotalsCalculator (N taxes), InvoiceDocumentData, report/view-model updates.
- `src/InvoicingApp.Data`: migration 003 (taxes table, customer_taxes, invoice tax snapshot table, data conversion from old columns), new ITaxRepository + SQLite impl, customer/invoice repo changes.
- `src/InvoicingApp`: Settings Taxes tab, customer form multi-select taxes + payment terms, invoice totals panel, PDF/Excel tax rows, TaxesCollectedReport.
- Tests: snapshot-immutability, totals, customer, report, and E2E tests reworked for the new model.
