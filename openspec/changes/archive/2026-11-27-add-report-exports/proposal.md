# Proposal

## Why

The app exports individual invoices, but the freelancer also needs year-end and tax-time summaries — an invoice listing (optionally filtered to one customer and/or year) and taxes collected. These reports will keep growing, so adding one must not require touching the framework each time.

## What Changes

- Add a report framework: each report is a single self-contained class with a title, a way to fetch its rows from the repositories, and format writers (PDF, Excel, CSV). Adding or editing a report = adding/editing one class.
- Ship two reports:
  - **Invoice listing** — all invoices with number, date, customer, status, total; optional filters: customer, year, status. Its PDF layout lives in one editable QuestPDF class.
  - **Taxes collected** — per-invoice tax amounts (HST, or GST+PST) with totals, optional filters: customer, year.
- New "Reports" page in the navigation: pick a report, set its filters, preview the rows on screen, export to PDF, Excel, or CSV via the existing save-file dialog pattern.

## Capabilities

### New Capabilities
- `report-export`: Running summary reports over stored invoices (listing, taxes collected) with on-screen preview and PDF/Excel/CSV export, extensible one-class-per-report.

### Modified Capabilities
- None. Single-invoice export (`invoice-export`) is unchanged.

## Impact

- New `Reports` page (nav item, VM, view) in `src/InvoicingApp` + `Core/ViewModels`.
- New report classes in `src/InvoicingApp.Core` (data shaping, Excel/CSV via ClosedXML/CsvHelper) and PDF writers in `src/InvoicingApp` (QuestPDF).
- No schema changes; reports read via existing repositories.
- No new dependencies.
