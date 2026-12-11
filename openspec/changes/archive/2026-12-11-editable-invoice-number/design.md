# Design

## Context

Draft invoices store `number` as NULL today; `SqliteInvoiceRepository.Finalize` generates `Invoice{next:00000}` from the settings counter, collision-checks it against stored invoices, and increments the counter inside one transaction. `Update` persists only customer/date/notes. The editor header panel (customer + date) is already gated `IsEnabled={Binding IsDraft}`. The `invoices.number` column exists and is nullable — no migration.

## Goals / Non-Goals

**Goals:**
- Draft-persisted number honored at finalization; collision refuses finalize; watermark suggests the generated-next number.

**Non-Goals:**
- No validation of number format (free text, e.g. "2026-042" is allowed).
- No DB UNIQUE index on `number`; collision enforcement stays in the finalize transaction.
- No change to Reopen (already releases the number) or to the settings counter UI.

## Decisions

- **Suggestion source: `IInvoiceRepository.SuggestedInvoiceNumber()`** — new method returning the next number as bare five-digit digits (e.g. "00042"), implemented next to `Finalize`; only `Finalize` adds the `Invoice` prefix, so the field and watermark never show it. Alternative rejected: adding `ISettingsRepository` as a 5th VM constructor dependency (touches DI wiring and every test fixture) and duplicating the format string in the VM.
- **Persist via existing `HeaderParams`** — add `number` to the shared params object; `Update`'s UPDATE statement gains `number = $number`, `Add`'s INSERT gains the column. Both writes flow through the same path the VM already uses on Save. The draft stores the raw field value (digits or free text); the `Invoice` prefix and five-digit left-padding are applied once, at finalization.
- **`Finalize` formats the assigned number**: read `number` alongside status in the opening SELECT; when set (after trim), assign `"Invoice" + stored.PadLeft(5, '0')` and skip the counter increment; otherwise assign `"Invoice" + next.PadLeft(5, '0')` and increment as today. Collision check unchanged but now covers both paths, with the refusal message telling the user to clear or change the invoice number (preset) vs. adjust the settings counter (generated). Transaction rollback already guarantees the refused case changes nothing.
- **VM: `[ObservableProperty] string NumberText`** loaded on invoice selection (`invoice.Number ?? ""`) and written back on Save as `string.IsNullOrWhiteSpace ? null : NumberText.Trim().PadLeft(5, '0')` — the same padding `Finalize` applies, so the field and the stored draft show the padded digits immediately. `SuggestedNumber` is a plain observable property refreshed on selection change and after finalize/save.
- **UI: one TextBox** in the existing draft header panel next to the date picker, `Watermark="{Binding SuggestedNumber}"`, `Width="160"`. The panel's existing `IsEnabled={Binding IsDraft}` gating covers the disabled-on-non-draft scenario; no extra wiring.

## Risks / Trade-offs

- [Two drafts can hold the same preset number] → by design: first finalize wins, the second refuses with the collision warning, user edits the number.
- [Watermark can go stale between selection and finalize] → acceptable: it is a hint, `Finalize` is the authority; refreshed at the two moments the counter can move (finalize) or selection changes.
- [Finalize's format string and suggestion method could drift] → both live in `SqliteInvoiceRepository`; a test asserts finalize assigns `"Invoice" + suggestion`.
