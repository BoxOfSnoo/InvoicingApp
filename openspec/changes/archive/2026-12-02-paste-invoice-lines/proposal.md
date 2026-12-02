# Proposal

## Why

Commissions are tracked in a stable spreadsheet (date, reference number, description, optional amount). Today getting those rows into a draft invoice means exporting a file and using the import dialog; copying cells and pasting them directly is faster and matches how the spreadsheet is actually used. Dates and reference numbers are also only embeddable as free text today — storing them as separate line fields keeps them editable and reusable instead of locked inside a description string.

## What Changes

- New "Paste Lines" action on the draft invoice editor: reads tab-separated clipboard text (cells copied from Excel) and appends one detail line per row.
- When the pasted layout doesn't match — more than four columns, a date cell that won't parse, or an amount cell that isn't numeric (currency symbols ignored) — a mapping picker opens first: each field is assigned a pasted column (or none), an example row is shown, and a live preview shows how it parses. The mapping is not remembered between pastes.
- Pasted columns are positional and headerless: date, reference number, description, optional amount. The date is parsed and stored as an actual date in a new per-line Date field; the reference number goes into a new per-line Ref field; the amount becomes the unit price; quantity is always 1. A date cell that fails to parse falls back into the description text so no content is lost.
- Line date and reference become first-class stored fields on every invoice line: a schema migration adds the columns, the draft editor gains editable Date (calendar picker with typed validation) and Ref columns, and printed/exported line text composes `"<MMM-dd date> – <Ref> <Description>"` when the fields are present (formatting applied at render time, never stored).
- Solidtime-imported lines store the entry date in the new Date field, rendered `MMM-dd` at line-text composition time.
- Existing invoices are not backfilled: old lines keep their text and carry empty date/ref fields.
- Rows with an empty description are skipped and reported. Paste is restricted to draft invoices, like file import.

## Capabilities

### New Capabilities

(none)

### Modified Capabilities

- `invoice-import`: new requirement — paste spreadsheet cells from the clipboard into a draft invoice as detail lines (headerless, positional columns, quantity 1, populating the new date/ref fields), with a column-mapping picker when the pasted layout has extra columns or fails the positional parse.
- `invoice-management`: modified requirement — detail lines carry editable date and reference fields in addition to description, quantity, and unit price; line text shown on exports composes the three.
- `solidtime-integration`: modified requirement — selected entries store their date in the line's Date field (`MMM-dd`), with the description stored without the date prefix.

## Impact

- `src/InvoicingApp.Data/Migrations/`: new script adding `date` and `ref` columns to `invoice_lines` (empty-string defaults; no backfill).
- `src/InvoicingApp.Data/Repositories.cs`: line read/insert includes the new columns.
- `src/InvoicingApp.Core/Models.cs`: `InvoiceLine` gains an observable nullable date field, an observable `Ref` property, and a composed display text that formats the date `MMM-dd` at render time.
- `src/InvoicingApp.Core/SpreadsheetImport.cs` (or sibling): clipboard TSV parser with optional field-to-column mapping.
- `src/InvoicingApp.Core/Solidtime.cs`: `SolidtimeProjection` stores entry date in the Date field.
- `src/InvoicingApp.Core/ViewModels/InvoiceListViewModel.cs`: paste command using existing `AddImportedLines`.
- `src/InvoicingApp/Views/InvoiceListView.axaml`: Paste Lines button + Date and Ref columns in the draft editor; plus a small mapping-picker dialog (field-to-column combos, example row, live preview).
- `src/InvoicingApp/Reports/InvoiceReport.cs`, `src/InvoicingApp/Exports/InvoiceExcelReport.cs`: render composed line text.
- No new dependencies. File import (.xlsx/.csv dialog) is unchanged.
