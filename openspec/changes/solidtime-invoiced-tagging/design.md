# Design

## Context

See proposal.md — Why. Current state that shapes the approach:

- `SolidtimeEntry` carries no id; both connectors drop it (API parses `entry.id` but discards it; the SQL script never selects it).
- The picker boundary (`BuildSelectedLines` → `InvoiceLine[]`) is where ids would be lost.
- `invoice_lines` schema: `(invoice_id, description, quantity, unit_price, level, kind, date, ref)`; migrations are numbered embedded SQL (`MigrationRunner`, next free: 015).
- `Finalize` is a pure SQLite transaction; `InvoiceListViewModel.FinalizeInvoice` is synchronous.
- Both connectors are read-only by design; `NpgsqlSolidtimeConnector` forces `default_transaction_read_only = on`.
- solidtime API facts (verified against solidtime's openapi.json / routes): tags are **UUIDs**, not names (`GET /tags` lists them, `POST /tags` creates); `PUT /time-entries/{id}` accepts `tags` (replaces the list; openapi marks `start`/`end` required); `PATCH /time-entries` bulk-applies identical `changes` to many ids. Time-entry resources return tags as id strings.

## Goals / Non-Goals

**Goals:**
- Entry id survives extraction → picker → line → persisted draft.
- One tagging step after finalize: `invoiced` + assigned invoice number + invoice year, API mode only.
- Failure is visible, retryable, idempotent; finalize never blocked by solidtime.

**Non-Goals:**
- Untagging on reopen (manual fix in solidtime).
- Tagging in PostgreSQL (direct) mode.
- Backfilling ids for existing invoices/lines.
- Detecting or preventing the same entry being imported into two drafts.

## Decisions

1. **Entry id lives on `invoice_lines` (new nullable `solidtime_entry_id` column, migration 015), not a separate mapping table.**
   Lines are the unit of import: deleting an imported line naturally removes its link, and line edits (description, qty) don't affect the id. A mapping table would need sync logic against line deletion for no gain. Provenance ("which transaction updated this") = query lines by entry id; the invoice number tag on the entry records it on solidtime's side too.

2. **Tagging is API-mode only; the interface grows one write method.**
   `ISolidtimeConnector` gains `TagEntries(settings, entryIds, tagNames)`; `SolidtimeConnectorRouter` routes by connection mode as today; `NpgsqlSolidtimeConnector` throws (read-only guarantee, no solidtime-schema coupling). The finalize flow only calls it when the connection type is API. Alternative — a separate `ISolidtimeTagger` interface — rejected: the router already exists and callers keep one dependency.

3. **Tags are merged with the entry's existing tags, not replaced.**
   The filter change makes other-tagged entries visible; replacing would silently drop unrelated tags. Merge = existing tag ids + resolved new tag ids; inherently idempotent (re-tagging adds nothing). The API returns tag ids on entries, so the merge needs no extra reads.

4. **Tag resolution: one `GET /tags` per tagging run; create missing tags with `POST /tags`.**
   Needed names: `invoiced` (fixed), the assigned number (`Invoice00005`), the invoice year (`2026` = year of the invoice date). The invoice-number tag is created per invoice — one tag per invoice grows the tag list, which matches the user's existing manual habit.

5. **Bulk `PATCH /time-entries {ids, changes:{tags}}` per invoice, falling back to per-entry `PUT`.**
   One request per invoice is the intent; whether bulk `changes` accepts `tags` must be verified against the target solidtime version during implementation. Fallback: per-entry `PUT` resending `start`/`end` (openapi marks them required) plus merged tags. Per-entry `PUT` response/errors also give per-entry failure detail for the status message.

6. **Unbilled filter becomes "no `invoiced` tag".**
   API: resolve the `invoiced` tag id once per pull (`GET /tags`), skip entries whose tag list contains it — replaces the current "skip any tagged entry". SQL: default script swaps `te.tags = '[]'` for a `NOT EXISTS` against `jsonb_array_elements_text(te.tags)` joined to `tags` on `name = 'invoiced'`. Custom scripts are the user's responsibility; the script's doc comment states the convention.

7. **Extraction returns the id as an optional column.**
   Default script selects `te.id AS solidtime_id`; API connector parses `entry.id`. `NpgsqlSolidtimeConnector` reads the column when present, tolerates its absence (custom scripts) → id null → line untaggable, no error. Required-column error list stays as-is.

8. **Trigger and retry.**
   `FinalizeInvoice` keeps the SQLite transaction untouched; after it commits, the (now async) command collects the invoice's line ids and calls `TagEntries`, reporting success/failure via `StatusMessage`. A failed tag leaves the invoice finalized; a "Tag entries" action on the selected finalized invoice (API mode) re-runs the same call — idempotent by decision 3.

## Risks / Trade-offs

- [Bulk PATCH may not support `tags` on older solidtime versions] → verify at implementation; per-entry `PUT` fallback already designed (decision 5).
- [`PUT` requires `start`/`end` per openapi] → fallback resends them from the fetched entry; extraction already has the data.
- [Reopen + re-finalize with a different number tags entries with both numbers] → accepted; merge keeps both, user fixes manually (their stated workflow).
- [Same entry imported into two drafts gets tagged twice] → out of scope; second invoice's number tag is additive.
- [Extra `GET /tags` per pull and per tagging run] → negligible; one request, cacheable within the run.
- [Existing lines have no id] → never tagged; no backfill, no migration risk beyond an additive nullable column.

## Migration Plan

Migration 015 adds `solidtime_entry_id TEXT` (nullable) to `invoice_lines`; additive, no data movement. Rollback = column simply unused. No settings or credential changes.
