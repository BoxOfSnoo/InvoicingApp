# Design

## Context

Greenfield desktop app; no existing code. Targets .NET 10 (current LTS) with Avalonia 11.x. Constraints from proposal: single-user, C#/AvaloniaUI, MVVM, testable, SQLite v1 behind a swappable provider interface, solidtime read via user's SQL script, QuestPDF for PDF, Canadian GST/PST/HST per customer.

## Goals / Non-Goals

**Goals:**
- MVVM with view models free of data-access and rendering code, unit-testable with fakes.
- One repository interface set; SQLite the only implementation in v1, future providers additive only.
- Correct Canadian tax math (GST+PST or HST per customer) in one shared totals calculator.

**Non-Goals:**
- Postgres/MS-SQL/MySQL providers in v1 (interface only).
- Multi-user, networking, cloud sync, multi-currency, recurring invoices, time tracking inside the app.
- Writing to solidtime (invoiced tagging stays manual there).

## Decisions

### Solution layout (3 + 1 projects)
- `src/InvoicingApp.Core` — domain models (BusinessProfile, Customer, Invoice, InvoiceLine, TaxTreatment), repository interfaces, totals calculator, view models, import mapping logic.
- `src/InvoicingApp.Data` — SQLite repository implementations, migrations.
- `src/InvoicingApp` — Avalonia app: views, DI composition, exports (QuestPDF document, ClosedXML workbook).
- `tests/InvoicingApp.Tests` — xUnit.

Alternative: single project — rejected; Core must compile without Avalonia/QuestPDF for fast, dependency-free VM tests.

### MVVM framework: CommunityToolkit.Mvvm
Source-generated `[ObservableProperty]`/`[RelayCommand]`, standard pairing with Avalonia. Alternative: ReactiveUI — more machinery, no benefit for this scale.

### Data access: Dapper over `DbConnection`
Repository interfaces in Core; SQLite implementations use `Microsoft.Data.Sqlite` + Dapper. SQL kept to an ANSI subset (no provider-specific syntax in v1 statements) so a future provider needs only a connection factory + dialect tweaks. Alternatives: EF Core provider switching (heavy, migration friction for 6 tables), raw ADO.NET (hand-mapping boilerplate).

### Migrations: sequential script runner
`_schema_migrations` table records applied integer versions; runner applies pending embedded `.sql` scripts in order on startup, each in a transaction. Alternative: FluentMigrator/EF migrations — dependency + ceremony for one provider. Default database file: `%APPDATA%\InvoicingApp\invoices.db`; path shown in Settings alongside the backup command.

### Money: `decimal` end-to-end
Line total = `quantity * unitPrice` unrounded; subtotal = sum of line totals; tax = `subtotal * rate` rounded half-up (AwayFromZero) to 2 decimals per tax component; grand total = subtotal + rounded taxes. Rounding lives only in `InvoiceTotalsCalculator` (Core), used by screen, PDF, and Excel — guaranteeing the export-preserves-cents requirement.

### Tax model
`Customer.TaxTreatment` as a discriminated choice: `Hst(rate)` | `GstPst(gstRate, pstRate)`. Totals calculator emits 1 or 2 tax lines from this; no other code branches on tax type. At finalization the invoice stores a copy of the treatment (line prices are always stored per line), so later customer edits never rewrite history: finalized/paid totals compute from the snapshot, drafts recompute live from the customer profile.

### Invoice numbering
Counter row in settings, user-settable (to continue an existing series; app refuses values colliding with a stored invoice's number). On finalization (single transaction): assign `Invoice` + five zero-padded digits from the counter, then increment. Deterministic, gap-free per finalize transaction; no year component — matches the user's existing `InvoiceXXXXX` file naming.

### solidtime integration
`Npgsql` connection built from settings; session opened with `default_transaction_read_only=on` as a guard (plus app never issues writes). The extraction SQL is user-editable in settings and ships pre-filled with the user's existing script (unbilled = `is_billable` with empty `tags` jsonb; hours quarter-hour-rounded via CEILING; columns: `project`, `task_date`, `hours_decimal`, `description`, `time_spent`, `billable_rate`). The app reads those columns by name and ignores extras — no schema knowledge of solidtime in the app; the script owns that.

Line defaults from a selected entry: quantity = `hours_decimal`, unit price = `billable_rate` falling back to the customer's rate, description = `"{task_date} – {description} ({time_spent})"` (editable). Invoiced-tagging stays manual in solidtime: after invoicing, the user tags entries there, and the script's empty-tags filter drops them from future pulls.

### Spreadsheet import
ClosedXML reads `.xlsx`; CsvHelper reads `.csv`. Header-name matching (case-insensitive contains: "desc"/"task"/"job" → description, "hour"/"qty"/"quantity" → quantity, "rate"/"price" → unit price) suggests mapping; user adjusts in a mapping step. Validation errors collected per row and shown before import commits.

### Exports
QuestPDF with `Settings.License = LicenseType.Community` (freelancer revenue under threshold — no watermark). Excel via ClosedXML, one sheet mirroring the PDF layout. Both consume the same `InvoiceTotalsCalculator` output; default filename is the invoice number itself (`Invoice00042.pdf` / `Invoice00042.xlsx`), so re-exports replace cleanly.

### UI structure
Views: InvoiceList, InvoiceEdit (lines, import, solidtime pick), CustomerList/Edit, BusinessProfile, Settings (DB location, solidtime connection + script, test button). DI via `Microsoft.Extensions.DependencyInjection`; view models registered singleton/transient accordingly; file dialogs through a thin `IFileDialogService` interface so VMs stay headless-testable.

## Risks / Trade-offs

- [QuestPDF Community license invalid if revenue exceeds $1M/yr] → runtime throws on init; switch to Professional license, no code change.
- [solidtime schema changes break the extraction script] → script is user-editable in Settings; app treats it as opaque SQL, so fixes need no app release.
- [SQLite file corruption/loss] → single-file DB; provide "Backup database" (copy file) in Settings. shortcut: no auto-backup, user backs up manually until asked for more.
- [GST/PST rounding rules vary by province/line-vs-invoice basis] → v1 rounds per invoice on subtotal; acceptable for a freelancer's billing; revisit if a customer disputes.
- [Header-inference guesses wrong column] → mapping step is always user-confirmable; bad guesses cost one click, not bad data.
