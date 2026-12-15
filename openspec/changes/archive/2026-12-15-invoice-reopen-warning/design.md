# Design

## Context

See proposal.md — Why. Current state: `InvoiceRepository.Reopen` nulls the number and drops the tax snapshot in one transaction; the only feedback is `InvoiceListViewModel.StatusMessage`, a transient orange-red line in the bottom toolbar (`InvoiceListView.axaml` line 57). The app already has a confirm-before pattern for destructive actions (`ConfirmDialog` + `ConfirmKind.Confirm`, routed through view Click handlers — see Mark paid / Delete in `InvoiceListView.axaml.cs`). Latest migration is 015 (`solidtime-invoiced-tagging`, in flight but its code is already in the repo). Finalization tagging stamps solidtime entries with `invoiced`, the number, and the invoice year; reopening does not remove those tags.

## Goals / Non-Goals

**Goals:**
- Reopen is confirmed with the burned-number consequence stated up front.
- Retired numbers (with tags and date) persist per invoice and render as a boxed note above the action buttons, surviving reloads.

**Non-Goals:**
- No change to finalization, the counter, exports, or solidtime tag state.
- No tracking of whether tagging actually succeeded in solidtime (no local record exists today).
- No history browsing UI beyond the note; no undo of a reopen.

## Decisions

1. **Confirm before reopen, via the existing `ConfirmDialog`.** The Reopen button moves from direct command binding to a view Click handler (`OnReopenInvoice`) calling the existing `ConfirmAsync`, message names the number being retired. Decline/close = no-op. Matches Mark paid / Delete. Alternative — an informational dialog after reopening — rejected: the app's convention for destructive actions is confirm-before, and an after-the-fact notice cannot prevent an accidental burn. The VM command keeps its guards and status message unchanged.

2. **New `invoice_history` table (migration 016), not a column on `invoices`.**
   ```sql
   CREATE TABLE invoice_history (
       id         INTEGER PRIMARY KEY AUTOINCREMENT,
       invoice_id INTEGER NOT NULL REFERENCES invoices (id) ON DELETE CASCADE,
       number     TEXT NOT NULL,
       tags       TEXT NOT NULL DEFAULT '',
       retired_at TEXT NOT NULL
   );
   ```
   An invoice can be finalized → reopened → re-finalized repeatedly, so one retired-number column would not suffice; cascade delete keeps drafts clean. `Reopen` inserts the row inside its existing transaction (number read before it is nulled). Alternative — `previous_number` column — rejected: loses earlier retirements.

3. **Tags recorded at reopen time, derived in the repository.** The row's `tags` is the tag set finalization applies: `invoiced,<number>,<invoice year>` — the same rule as `InvoiceListViewModel.TagSolidtimeEntriesAsync`, duplicated as one inline expression in `Reopen` rather than plumbed through the VM (which alone knows the connection mode). Trade-off accepted: in database connection mode finalization never tags, so the recorded set documents the numbering history's tags rather than a confirmed solidtime state; the note presents them as the tags associated with the retirement. Alternative — VM passes tags into `Reopen` — rejected: extra signature plumbing for a three-token display string.

4. **Note rendered as one preformatted string, not a list control.** `InvoiceListViewModel` gains `HistoryNote` (multi-line text: one line per retirement — number, date, tags) and `HasHistory`, loaded in `OnSelectedInvoiceChanged` alongside the editor fields and refreshed by the existing `ReloadAndReselect` after reopen. The view adds a shaded, rounded `Border` (matching the app's boxed-idiom, e.g. the New Invoice bar) between the `StatusMessage` line and the button row, `IsVisible` bound to `HasHistory`. Alternative — `ItemsControl` over entries — rejected: short lists, single wrapped `TextBlock` matches the existing status-line idiom.

## Risks / Trade-offs

- Migration 016 on existing databases → additive `CREATE TABLE` only, no data movement; older app versions simply ignore the table.
- Tag line slightly misleading in database connection mode (tags never applied) → recorded set is deterministic from the retired number; wording stays factual ("tags" associated with the retirement), and the tagging feature is API-mode-centric in practice.
- Tag rule duplicated between VM tagging and repository history → one inline expression each; if the rule changes, both sites update (noted in code comment).
- In-flight `solidtime-invoiced-tagging` change touches the same Reopen area → no overlap: this change adds a history row and a dialog; it does not touch solidtime tags or migration numbering (016 follows 015).

## Migration Plan

Ship migration 016 with the app; `MigrationRunner` applies it once per database on open. No rollback step needed — the table is inert for older versions.
