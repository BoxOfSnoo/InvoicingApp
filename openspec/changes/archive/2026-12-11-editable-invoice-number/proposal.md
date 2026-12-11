# Proposal

## Why

Invoice numbers are only assigned at finalization, so a user who wants a specific number (continuing an external series, matching a pre-printed document) cannot set it, and only finds out about a numbering problem via the settings screen. Letting drafts carry their intended number — with the suggested next number shown as a watermark — makes numbering visible and editable before the point of no return.

## What Changes

- Draft invoices get an editable invoice number field in the editor header, enabled only for drafts.
- The field's watermark suggests the number finalization would assign next (from the settings counter, e.g. Invoice00042).
- A number entered on a draft is persisted with the draft and survives save/reload; clearing the field clears the stored number.
- Finalization uses the draft's stored number when one is set; otherwise it generates the next sequential number as today.
- If the number being finalized (stored or generated) is already used by a stored invoice, finalization is refused with a warning naming the number; the invoice stays a draft and no state changes.
- The settings counter advances only when a number is generated (a finalized preset number does not consume a counter value).
- Reopening a finalized invoice still releases its number (unchanged behavior, now also applies to preset numbers).

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities

- `invoice-management`: numbering lifecycle — new requirement for a draft-persisted invoice number; the "Finalization assigns an immutable invoice number" requirement is modified so finalization honors a preset draft number and refuses on collision.
- `invoice-editor-ui`: new requirement for the draft invoice-number field with its suggested-number watermark.

## Impact

- `src/InvoicingApp.Core/Models.cs` (Invoice.Number semantics: drafts may carry a number) and `InvoiceListViewModel` (number text property, watermark suggestion, save/finalize wiring).
- `src/InvoicingApp.Data/Repositories.cs` (`Update` persists `number`; `Finalize` honors stored number, collision message names the stored number, counter advances only on generated numbers).
- `src/InvoicingApp/Views/InvoiceListView.axaml` (number TextBox in the draft header panel).
- Tests: repo-level finalize/persist tests, VM-level save/watermark tests.
- No schema migration: the `invoices.number` column already exists (nullable, unused for drafts today).
