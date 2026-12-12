# Design

## Context

See proposal.md — Why. The suggested filename is computed inline in `InvoiceListView.ExportAsync` (`src/InvoicingApp/Views/InvoiceListView.axaml.cs`):

```csharp
var suggested = (invoice.Number ?? $"Invoice{invoice.Id:00000}-draft") + "." + extension;
```

Draft numbers are stored bare (e.g. `00007`); the `Invoice` prefix is added only by `Finalize` (see `Repositories.cs` and the `editable-invoice-number` spec). The blank-number fallback uses the DB row id, which drifts from the counter whenever invoices are deleted. `InvoiceListViewModel` already owns the editor watermark via `IInvoiceRepository.SuggestedInvoiceNumber()`.

## Goals / Non-Goals

**Goals:**
- One correct default-filename rule for both PDF and Excel export (they share `ExportAsync`).
- The rule lives where the existing unit-test harness can reach it.

**Non-Goals:**
- Changing exported file contents, the watermark itself, or number assignment at finalize.
- Re-deriving filenames for already-exported files.

## Decisions

1. **Move the rule into `InvoiceListViewModel` as `SuggestedExportFileName(string extension)`.** The view's code-behind is not unit-testable; the VM holds the selected invoice, its status, and the repository. Alternative — fixing the inline expression in the view — is a smaller diff but leaves the behavior untested.
2. **Blank drafts take the number from `_invoiceRepository.SuggestedInvoiceNumber()`, not the cached `SuggestedNumber` property.** The property is a snapshot taken at selection time; the repository call is the authoritative counter and matches what finalize would assign. Alternative — reusing `SuggestedNumber` — risks divergence if the counter setting changed after selection.
3. **Draft stored numbers are used as-is** (already padded to five digits on save; non-numeric values like `2026-04` pass through unchanged). Finalized/paid numbers are used as-is (they already carry the `Invoice` prefix). No re-padding or re-prefixing in the filename.
4. **Branch on `InvoiceStatus.Draft`**, not on whether `Number` is null: a draft's stored number is bare digits and always needs the prefix and `-draft` suffix.

## Risks / Trade-offs

- [Unsaved editor edits to the number field are not reflected] → Export already renders the persisted document; the suggested name matches the persisted state. Pre-existing behavior, unchanged.
- [A blank draft's suggested number could collide at finalize] → The filename is only a save-dialog suggestion; the user can rename, and finalize's collision check is untouched.