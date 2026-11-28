# Design

## Context

App exports single invoices (QuestPDF `PdfExporter`, ClosedXML `ExcelExporter`). Repos expose all invoices with lines and tax snapshots; `InvoiceTotalsCalculator` computes totals from a snapshot or customer treatment. Reports read only existing repositories — no schema change.

## Goals / Non-Goals

**Goals:** one self-contained class per report; ship invoice-listing and taxes-collected reports; PDF/Excel/CSV export; on-screen preview; filters (customer, year, status where applicable).

**Non-Goals:** user-editable report definitions at runtime (editing = editing the class); report scheduling; drill-down to invoices; charts.

## Decisions

- **Report contract** (Core, `Reports.cs`):
  - `ReportColumn(Header, IsMoney)`, `ReportResult(Title, Columns, Rows, HasTotalsRow)` — rows are `IReadOnlyList<object>` cells (`string` or `decimal`); a totals row is the last row with `HasTotalsRow = true` so writers bold it.
  - `ReportFilterDescriptor(Key, Label, Options)` — a filter with `Options` renders as a ComboBox (customer, status), without as a TextBox (year). Empty selection/blank text = no filter.
  - `IReport { string Title; IReadOnlyList<ReportFilterDescriptor> Filters; ReportResult Run(IReadOnlyDictionary<string, string?> values); void WritePdf(ReportResult, string path); }`
- **Generic Excel/CSV writers live in Core** (`ReportFileWriters.WriteExcel/WriteCsv`): ClosedXML and CsvHelper are already Core references, and the tabular formats need no per-report code. Each report class calls them, so the class still owns all its outputs. Money cells become numeric Excel cells (`0.00` format) and plain `N2` in CSV.
- **Report classes live in the app project** (`src/InvoicingApp/Reports/`): each implements `IReport`, gets repositories via ctor, and carries its own QuestPDF document in `WritePdf` — the user-editable single class they asked for. Core stays QuestPDF-free, mirroring the existing `PdfExporter` split.
- **Two shipped reports:**
  - `InvoiceListingReport`: rows = number, date, customer, status, grand total (from `InvoiceTotalsCalculator` with `TaxSnapshot ?? customer.TaxTreatment`), ordered by date; filters: customer (options from repo), year (text), status (draft/finalized/paid).
  - `TaxesCollectedReport`: one row per invoice with its snapshot's tax label(s) and amount(s) — HST invoices get one tax column pair, GST+PST invoices two; plus a totals row. Filters: customer, year.
  - Tax labels/amounts come from the invoice snapshot via `InvoiceTotalsCalculator.Calculate(invoice, customer)` — same source as the printed invoice, so year-end tax numbers always match issued invoices.
- **Reports page**: `ReportsViewModel` (report list, selected report, filter value map, `Run` command, `Rows` for preview, three export commands) + `ReportsView`. Registration: each report class is one `AddSingleton` line in `AppServices` and one `NavItem` line in `MainWindowViewModel` (both one-time framework lines, matching "register it" in the spec).
- **Preview control**: add the `Avalonia.Controls.DataGrid` package (same Avalonia version) — dynamic columns per report; code-behind builds `DataGridTextColumn`s from `ReportResult.Columns`. Alternatives rejected: hand-built Grid (alignment work per report), third-party grids.
- **File saving**: reuse the `InvoiceListView.ExportAsync` pattern (StorageProvider save picker, `FileTypeChoices`). Default filename: report title (+ customer/year suffix when set).
- **Drafts in reports**: include drafts (marked as such in the status column) — the listing is a working tool, not only a tax record; taxes report naturally shows them but totals can be read with/without by filtering status.

## Risks / Trade-offs

- [Dynamic filter UI is minimal (ComboBox-or-TextBox)] → covers customer/year/status; a future exotic filter extends the descriptor.
- [DataGrid adds a package] → first-party Avalonia control; one theme include in App.axaml.
- [Reports recompute totals from stored lines] → if a stored line were edited post-finalization, report totals follow the data; but edits are refused for finalized/paid invoices, so this cannot drift.

## Migration Plan

Purely additive: new page, new classes, one DI/nav registration each. No migration, no config. Rollback = remove the nav item.
