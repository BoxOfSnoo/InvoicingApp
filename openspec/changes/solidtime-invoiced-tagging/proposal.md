# Proposal

## Why

Marking solidtime entries as invoiced is a manual step in solidtime after finalization, and nothing records which invoice touched which entry — errors have to be untangled by hand. The user already tags manually with `invoiced`, the invoice number, and the year; the app should do it and keep the provenance.

## What Changes

- Track the solidtime entry id from extraction through the picker onto invoice lines (new `invoice_lines` column, migration 015).
- After finalization succeeds, automatically tag the mapped entries in solidtime with `invoiced`, the invoice number as assigned (e.g. `Invoice00005`), and the invoice year (e.g. `2026`). Tags are resolved by name to tag ids via the solidtime tags API and created when missing.
- Finalization itself stays a local transaction and is never blocked by solidtime; tagging failures are reported and retryable (tagging is idempotent — the tag list is replaced, and unbilled entries carry no tags).
- Unbilled filter changes from "no tags at all" to "no `invoiced` tag", in both the API connector and the default SQL script; entries carrying other tags become visible again.
- Reopening an invoice does not remove tags (manual fix remains possible). Tagging is API-mode only; the PostgreSQL connector keeps its read-only guarantee.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `solidtime-integration`:
  - "Solidtime is read-only" becomes: API mode writes invoiced tags at finalization; PostgreSQL mode stays read-only.
  - The unbilled definition changes from "empty tags" to "no `invoiced` tag" ("Run configurable extraction query", "Extract unbilled entries over the solidtime API").
  - New requirements: tag the mapped entries after finalization with failure reporting and retry; carry the solidtime entry id from extraction onto invoice lines.

## Impact

- `SolidtimeEntry`, `SolidtimeApiConnector`, `NpgsqlSolidtimeConnector`, `SolidtimeDefaults.Script` (extraction returns/carries ids and the new filter).
- `SolidtimePickerViewModel` / `SolidtimeProjection`, `InvoiceLine`, `invoice_lines` schema (migration 015), `InvoiceRepository`.
- `ISolidtimeConnector` (write capability) + `SolidtimeConnectorRouter`; `InvoiceListViewModel.FinalizeInvoice` gains a post-finalize tagging step.
- Tests: `SolidtimeApiTests`, `RepositoryTests`, `EndToEndTests`.
