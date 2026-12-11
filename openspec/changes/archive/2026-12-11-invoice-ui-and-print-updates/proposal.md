# Proposal

## Why

The invoice and customer screens have inconsistent "new record" buttons (one above the list, one buried in the form panel), the invoice date is typed as free text (a class of user error a date picker removes), the customer dropdown truncates long names, and two invoice-printing gaps exist: the Modern Accent theme header omits the business address, and the Elegant Boutique theme drops the tax registration numbers that the `invoice-export` spec already mandates in every invoice footer.

## What Changes

- Invoice screen: replace the system-style "New Invoice" button with a full-width shaded rounded bar at the top of the invoice list (clicking creates a draft, same command).
- Customer screen: move the "New Customer" action out of the form panel to a matching full-width shaded rounded bar at the top of the customer list.
- Invoice screen: replace the free-text invoice-date TextBox with a date picker (YYYY-MM-DD display).
- Invoice screen: widen the customer dropdown to three times its current width (~700px) so long customer names are visible.
- PDF invoice themes: Modern Accent header band shows the business address under the business name.
- PDF invoice themes: Elegant Boutique prints the tax registration numbers in its footer, bringing it into compliance with the existing "Per-tax registration numbers on exports" requirement (the other four themes and the Excel export already comply).

## Capabilities

### New Capabilities

- `customer-editor-ui`: how the customer screen is operated (list layout and the "New Customer" bar), mirroring `invoice-editor-ui` for the customer page.

### Modified Capabilities

- `invoice-editor-ui`: ADDED requirements for the New-Invoice bar placement/style, the date picker, and the widened customer dropdown.
- `invoice-export`: ADDED requirement for the Modern Accent header band showing the business address. (The missing Elegant Boutique registrations are an implementation defect against an existing requirement — no spec delta for it, but tasks include the fix and a test.)

## Impact

- `src/InvoicingApp/Views/InvoiceListView.axaml` (bar + date picker + dropdown width) and `InvoiceListView.axaml.cs` if the bar uses the code-behind click pattern.
- `src/InvoicingApp/Views/CustomerListView.axaml` (+ `.axaml.cs` if needed).
- `src/InvoicingApp.Core/ViewModels/InvoiceListViewModel.cs`: date text (`DateText`) replaced by a bound date value consumed by `TryGetDate`.
- `src/InvoicingApp/Reports/InvoiceReport.cs`: Modern Accent header, Elegant Boutique footer.
- Tests: `InvoiceListViewModel` date tests, a footer/theme rendering test.
- Note: `InvoiceListView.axaml` and `InvoiceReport.cs` currently carry unrelated uncommitted user edits; this change layers on top without touching those edits.
