# Proposal

## Why

The suggested export filename for draft invoices is wrong in both draft cases. A draft with a preset number (stored as bare digits, e.g. `00007`) exports as `00007.pdf` — missing the `Invoice` prefix and the `-draft` suffix. A draft with no number exports as `Invoice<row-id>-draft.pdf` (e.g. `Invoice00007-draft.pdf`), using the database row id instead of the watermark's suggested next number (`00003`), so the filename does not match the number the invoice will actually get.

## What Changes

- Draft exports (PDF and Excel) default to `Invoice<number>-draft`, where `<number>` is the draft's stored number, or the suggested next number shown as the editor watermark when the draft has no number.
- Finalized and paid exports keep defaulting to the full invoice number (e.g. `Invoice00042.pdf`) — unchanged.
- The filename rule moves out of the view's inline expression into a testable `InvoiceListViewModel` method; the save file picker uses it for both PDF and Excel.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `invoice-export`: the "Export to PDF" requirement's default-filename rule is corrected and extended for drafts (preset-number and blank-number cases); the "Export to Excel" requirement states it uses the same default-filename rule.

## Impact

- `src/InvoicingApp.Core/ViewModels/InvoiceListViewModel.cs`: new suggested-filename method.
- `src/InvoicingApp/Views/InvoiceListView.axaml.cs`: `ExportAsync` uses the new method instead of the inline `invoice.Number ?? $"Invoice{invoice.Id:00000}-draft"` expression.
- `tests/InvoicingApp.Tests/InvoiceListViewModelTests.cs`: new tests for the three cases (preset-number draft, blank-number draft, finalized invoice).
- No schema, repository, or document-content changes; exported file contents are untouched.