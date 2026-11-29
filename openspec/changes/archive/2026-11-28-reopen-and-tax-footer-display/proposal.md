# Proposal

## Why

Users finalize an invoice, then discover a line or date needs fixing — today the only path is deleting nothing (finalized invoices can't be edited or deleted), so mistakes are permanent. Separately, invoice tax lines show "HST (No. 123456789)" in a narrow totals column: long registration numbers are clipped, and the rate is invisible.

## What Changes

- Add **Reopen** action: a finalized invoice returns to draft status so it can be edited and re-finalized. Paid invoices stay immutable. The invoice number and tax snapshot are cleared; re-finalizing assigns the next sequential number (the old number is freed, not reused).
- Tax line labels become `HST (13%)` — name plus percentage, no registration — on screen, PDF, and Excel.
- Registration numbers move to the invoice footer (PDF: footer notes area; Excel: line(s) below the totals block), so they are fully visible.
- On-screen totals panel shows the percentage too (`HST (13%)` instead of `HST`).

**BREAKING:** Reopening a finalized invoice discards its number. The invoice-management requirement "Finalized invoices SHALL NOT allow line edits" is loosened: a finalized invoice still can't be edited directly, but it can be reopened to draft. The invoice-export requirement that registrations print "beside its tax line" changes to "in the invoice footer".

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `invoice-management`: finalized invoices can be reopened to draft (number and tax snapshot cleared); on-screen tax line labels include the percentage.
- `invoice-export`: exports show tax lines as `Name (Rate%)` and print registration numbers in the footer instead of beside tax lines (PDF all 5 themes, Excel below the totals block).

## Impact

- `src/InvoicingApp.Data/Repositories.cs` — new `Reopen(id)` (status → draft, clear number, delete `invoice_taxes` snapshot).
- `src/InvoicingApp.Core/ViewModels/InvoiceListViewModel.cs` — Reopen command + button visibility; label helper.
- `src/InvoicingApp.Core/InvoiceDocumentData.cs` — `TaxLabel` drops registration, adds percentage.
- `src/InvoicingApp/Reports/InvoiceReport.cs` — footer registration lines in all 5 themes.
- `src/InvoicingApp/Exports/InvoiceExcelReport.cs` — tax label + registration row(s) below totals.
- `src/InvoicingApp/Views/InvoiceListView.axaml` — Reopen button; on-screen tax label with percentage.
