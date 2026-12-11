# Design

## Context

Invoice and customer lists are `ListBox` columns in a two-column `Grid`; the "New Invoice" button is docked above the invoice list, while "New Customer" lives in the right-hand form panel. Invoice date is a free-text `TextBox` bound to `InvoiceListViewModel.DateText` (string, `TryGetDate` shows a parse-error status message). The customer `ComboBox` fills a column with `MinWidth="350"`. `InvoiceReport.cs` renders 5 PDF themes; `FooterNotes` already prints `data.RegistrationLines` for 4 themes, but `ComposeElegantBoutique` has its own centered footer that skips them. `ComposeModernAccent`'s blue band shows only name + invoice number.

## Goals / Non-Goals

**Goals:**
- One shared look for the "new record" bar on both list screens.
- Date entry without a parse-error path.
- Modern Accent header identity; Elegant Boutique footer compliance.

**Non-Goals:**
- Restyling any other buttons (toolbar icons keep the current look).
- Changing themes other than Modern Accent's header and Elegant Boutique's footer.
- Changing how the date is stored (`Invoice.InvoiceDate` stays `DateOnly`).

## Decisions

- **New-record bars: clickable `Border`, not a restyled `Button`.** Full-width `Border` with `CornerRadius="6"`, background `#14808080`, label centered — the exact pattern already used by the invoice screen's "add line" hint (`AddHint` in InvoiceListView.axaml). Click handled in code-behind (`PointerPressed` → `vm.NewCommand.Execute(null)`), matching `OnAddHintPressed`. Alternative considered: a `Button` with a custom ControlTemplate — more XAML for the same result.
- **Date: replace `DateText` string with a bound date property.** New `[ObservableProperty] DateTime InvoiceDate = DateTime.Today;` on `InvoiceListViewModel`; XAML binds `DatePicker.SelectedDate` two-way (DatePicker works in `DateTime?`). `TryGetDate` becomes `DateOnly.FromDateTime(InvoiceDate)` — the parse-error status message branch disappears. Old `DateText` assignments at draft-select/new-draft are replaced by assignments to the new property. Alternative: keep `DateText` and bind through a string converter — two sources of truth, not worth it.
- **Customer dropdown width: explicit `MinWidth="700"`** on the ComboBox (current effective width 350 × 200%); "to start with" — a single knob the user can retune.
- **Modern Accent header: `band.RelativeItem()` becomes a Column** — name (existing 18pt bold white), address below in white at smaller size (10pt), invoice number unchanged on the right.
- **Elegant Boutique footer: append registration lines** to the existing centered footer column (before "Thank you for your business."), reusing `data.RegistrationLines` — same loop `FooterNotes` already uses.

## Risks / Trade-offs

- [`DatePicker` binds `DateTime?` while drafts store `DateOnly`] → converter-free sync: VM property is `DateTime`; set from `DateOnly.ToDateTime(time)` when loading a draft; `TryGetDate` converts back.
- [`InvoiceListView.axaml` / `InvoiceReport.cs` carry unrelated uncommitted user edits] → this change edits different regions (list column, date field, theme compos functions); layered on top without touching those edits.
- [Bars are clickable `Border`s, so keyboard focus/accelerator behavior differs slightly from buttons] → acceptable; matches the existing add-line hint interaction.
- [700px dropdown squeezes the date field on narrow windows] → field row is inside a `ScrollViewer`; wrapping/scroll handles narrow widths.

## Migration Plan

Pure UI/render change, no data or config migration. Rollback = revert the commit.

## Open Questions

None.
