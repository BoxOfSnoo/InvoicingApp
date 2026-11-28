# Design

## Context

Today tax handling is the hard-coded `TaxTreatment` record (Hst | GstPst) on `Customer`, snapshotted onto `invoices` columns (tax_kind/tax_rate1/tax_rate2) at finalization, with three registration strings on `BusinessProfile` and a two-slot `InvoiceTotals` (TaxLabel1/2, TaxAmount1/2) consumed by screen, PDF, Excel, and TaxesCollectedReport. See proposal.md for motivation.

## Goals / Non-Goals

**Goals:**
- User-defined tax list; customers select zero or more taxes; per-customer payment terms.
- Finalization snapshots N taxes (name, rate, registration) immutably.
- One migration converts existing customers, invoice snapshots, and profile registrations.

**Non-Goals:**
- Per-line or per-item tax classes; compound taxes; tax-inclusive pricing.
- Province-aware automation (user sets up GST/PST/HST by convention; no province table).
- Historical number series changes, report filters beyond customer/year.

## Decisions

- **Model**: `TaxDefinition { Id, Name, Rate, Registration }` in Core. `Customer.TaxIds : List<int>` + `Customer.PaymentTerms` (string, default "Due on receipt"). New snapshot record `InvoiceTax { Name, Rate, Registration, Amount }`; `Invoice.Taxes` replaces `TaxSnapshot` (old `TaxTreatment` record deleted). `InvoiceDocumentData.TaxRegistrationText` replaced by per-tax lines.
- **Schema (migration 003)**: `taxes(id, name, rate, registration)`; `customer_taxes(customer_id, tax_id)`; `invoice_taxes(invoice_id, position, name, rate, registration)` replaces invoices.tax_kind/tax_rate1/tax_rate2; customers gain `payment_terms TEXT NOT NULL DEFAULT 'Due on receipt'`. Conversion in same migration: distinct HST treatments → one "HST" row each (rate-keyed); GST+PST → "GST"/"PST" rows; profile Hst/Gst/PstRegistration copied onto matching seeded rows; existing invoice tax_kind/rate rows rewritten into `invoice_taxes`; customers re-pointed via `customer_taxes`. Old columns dropped after conversion.
- **Totals**: `InvoiceTotalsCalculator` returns `Subtotal`, `List<InvoiceTax> Taxes`, `GrandTotal`; each tax = round(subtotal × rate, 2, AwayFromZero), applied to subtotal only. Finalized invoices compute from stored `invoice_taxes` rows (no live recompute); drafts compute from current taxes of selected customer.
- **Delete guard**: taxes deletable only when unreferenced by `customer_taxes` AND `invoice_taxes` — checked in one SQL EXISTS pair; refuse with message (mirrors customer delete refusal pattern).
- **UI**: Settings gains a Taxes TabItem — DataGrid-less simple ListBox + editor fields (name, rate %, registration), consistent with existing tab style. Customer form: `ItemsControl` of CheckBoxes over taxes + payment-terms ComboBox (editable: Due on receipt / Net 15 / Net 30 / Net 45 / Net 60). Invoice totals panel: ItemsControl over `Taxes` rows. PDF/Excel: one line per tax with registration inline (`HST (13%)  71.83  Reg 12345`); payment terms row uses customer terms when set, else profile default.
- **Reports**: TaxesCollectedReport columns built dynamically — one Amount column per distinct tax name found in the result set (ordered by first appearance); each invoice fills its own taxes' cells. InvoiceListingReport unchanged (Total only).
- **Rounding/format**: unchanged — percent entry in UI, fraction stored; money 2dp AwayFromZone only in calculator.

Alternatives considered: JSON column for snapshots (rejected: harder to query for the report), keep old two-slot totals + extra table (rejected: two models to maintain).

## Risks / Trade-offs

- [Migration complexity on real user DB] → conversion is pure SQL in one transaction; integration test runs the old-schema→new-schema path with seeded old data before/after.
- [Report with many taxes gets wide] → acceptable for a freelancer's tax count (2–3); shortcut: no horizontal scrolling strategy, columns stay narrow.
- [Customer tax list grows] → taxes referenced from Settings tab and customer form; small lists, no search needed (shortcut: revisit if tax count > ~20).

## Migration Plan

Single embedded SQL migration (003) — runner is already transactional and ordered. Rollback = restore DB file copy (existing backup feature). No code path reads dropped columns after migration.

## Open Questions

None — QST is just a named tax the user creates (e.g. "QST"); no special-casing anywhere.
