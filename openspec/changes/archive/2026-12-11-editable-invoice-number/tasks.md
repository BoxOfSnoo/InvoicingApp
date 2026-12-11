# Tasks

## 1. Repository layer

- [x] 1.1 Add `number` to `HeaderParams` so `Add` and `Update` persist the draft's number; verify a new repo test shows a number set on a saved draft survives save + reload, and clearing it clears the stored value
- [x] 1.2 Add `IInvoiceRepository.SuggestedInvoiceNumber()` implemented in `SqliteInvoiceRepository` from the settings counter; verify a repo test asserts it returns `Invoice{next:00000}` and equals the number the next blank draft finalize assigns
- [x] 1.3 Make `Finalize` honor the stored number (read it in the opening SELECT, use verbatim, skip counter increment; generate + increment only when unset) and refuse with a warning naming the number on collision; verify repo tests: preset "2026-042" finalizes as "2026-042" with counter unchanged; preset colliding with a stored invoice throws, invoice stays draft with no number assigned and counter unchanged
- [x] 1.4 Strip the `Invoice` prefix from the editor: `SuggestedInvoiceNumber` returns bare five-digit digits, and `Finalize` assigns `"Invoice" + number.PadLeft(5, '0')` for both preset and generated paths; update repo + VM tests for the new formats

## 2. View model

- [x] 2.1 Add `NumberText` + `SuggestedNumber` observable properties to `InvoiceListViewModel`: load from selected invoice (trimmed, "" when null), write back on Save (blank → null, otherwise trimmed), refresh suggestion on selection change and after finalize; verify VM tests: watermark suggestion shown for blank draft, stored number fills the field, save persists typed number, blank save clears it
- [x] 2.2 Wire the finalized-collision path: `FinalizeInvoice` already surfaces repository `InvalidOperationException` messages as status; verify a VM test asserts the refusal message names the invoice number and the selection still shows a draft
- [x] 2.3 Pad the entered number on save: Save writes `NumberText.Trim().PadLeft(5, '0')` (same rule as Finalize) and refreshes the field so the padded value is visible; VM test: entering "42" stores and shows "00042"

## 3. View

- [x] 3.1 Add the invoice-number TextBox to the draft header panel in `InvoiceListView.axaml` (label + `Watermark="{Binding SuggestedNumber}"`, `Width="160"`, next to the date picker, inside the existing `IsEnabled={Binding IsDraft}` panel); verify the app builds and the field is disabled for finalized/paid invoices

## 4. Integration verification

- [x] 4.1 Run `dotnet test` (full suite green), publish Debug per AGENTS.md, and manually walk the spec scenarios: watermark on blank draft, type + save + reselect persists, finalize honors preset, collision warns and stays draft, counter unchanged on preset finalize, reopen still releases the number
