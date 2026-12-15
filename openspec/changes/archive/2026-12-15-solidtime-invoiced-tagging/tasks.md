# Tasks

## 1. Entry id through the data model

- [x] 1.1 Add migration `015_line_solidtime_id.sql` adding nullable `solidtime_entry_id` to `invoice_lines`; verify an existing test database opens and the migration is recorded in `_schema_migrations` (RepositoryTests startup path).
- [x] 1.2 Add `SolidtimeEntryId` to `InvoiceLine` and persist/load it in `InvoiceRepository` (line insert + select); verify a RepositoryTests round-trip keeps the id across save/reload.
- [x] 1.3 Add `Id` to `SolidtimeEntry`; `SolidtimeProjection.ToLines` sets it on child lines only; verify a projection unit test (children carry the id, summary lines do not).

## 2. Extraction: ids and the invoiced filter

- [x] 2.1 `SolidtimeApiConnector`: parse `entry.id`; resolve the `invoiced` tag id once per run via `GET /tags` and skip entries containing it instead of skipping all tagged entries; verify in SolidtimeApiTests — untagged and other-tagged entries listed with ids, `invoiced`-tagged skipped.
- [x] 2.2 Update `SolidtimeDefaults.Script` to select `te.id AS solidtime_id` and replace `te.tags = '[]'` with a `NOT EXISTS` against `tags.name = 'invoiced'`; update the script's doc comment to state the convention; `NpgsqlSolidtimeConnector` reads `solidtime_id` when present and tolerates its absence (connector test skipped — needs a live Postgres; the missing-column path relies on Npgsql `GetOrdinal` throwing `IndexOutOfRangeException`, verified against Npgsql sources).

## 3. Tagging write path (API mode)

- [x] 3.1 Add `TagEntries(settings, entryIds, tagNames)` to `ISolidtimeConnector`; `SolidtimeConnectorRouter` forwards by connection mode; `NpgsqlSolidtimeConnector.TagEntries` throws `InvalidOperationException`; verify unit tests for routing and the DB-mode refusal.
- [x] 3.2 Implement `TagEntries` in `SolidtimeApiConnector`: resolve tag names to ids (`GET /tags`), create missing tags (`POST /tags`), merge with each entry's existing tag ids, apply via bulk `PATCH /time-entries` with per-entry `PUT` fallback resending `start`/`end`; verify in SolidtimeApiTests with a mock handler — missing tags created, existing tags merged not replaced, re-tagging idempotent, per-entry API errors surfaced.

## 4. Finalize flow and retry

- [x] 4.1 Make `InvoiceListViewModel.FinalizeInvoice` tag after the SQLite finalize commits: when the connection type is API and the invoice has lines with solidtime ids, call `TagEntries` with `invoiced`, the assigned invoice number, and the invoice year; report success/failure via `StatusMessage`; a failure leaves the invoice finalized; verify with a VM test using a fake connector (success message, failure message, invoice stays finalized, no tagging when no ids).
- [x] 4.2 Add a "Tag entries" action on the selected finalized invoice, shown in API mode, re-running the same tagging call for its mapped lines; verify in an end-to-end test that retrying after a failure tags the entries and a second run changes nothing.

## 5. Integration verification

- [x] 5.1 Extend EndToEndTests to cover import → finalize → entries tagged over the mock API, and that tagged entries are excluded from the next pull; run the full test suite and publish the Debug build to `builds/` per AGENTS.md.
