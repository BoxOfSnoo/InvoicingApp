# Proposal

## Why

`src/InvoicingApp/Reports/InvoiceReport.cs` holds all 5 invoice PDF themes plus shared helpers in one 490-line file. Every theme tweak means scrolling past four unrelated layouts, and adding a theme means editing the same file again. Splitting themes into per-theme partial files makes each theme independently maintainable and adding one predictable.

## What Changes

- Split `InvoiceReport.cs` into per-theme partial class files (`InvoiceReport.ClassicMinimal.cs`, `InvoiceReport.ModernAccent.cs`, `InvoiceReport.ElegantBoutique.cs`, `InvoiceReport.BoldStatement.cs`, `InvoiceReport.CompactPro.cs`); the main file keeps the public API, the theme switch in `Build`, and shared helpers.
- Extract repeated sections into shared helpers: the colored header band (shared by Modern Accent and Bold Statement), the billed-to items, and the grand-total row styling.
- No behavior change: same public API (`Generate`, `RenderThemePng`, `ElegantBoutiqueFooterLines`), same PDF output per theme. Existing tests (`InvoiceThemeTests`, `InvoiceReportTests`, `EndToEndTests`) pass unchanged.

## Capabilities

### New Capabilities

None — pure refactor; no spec-level behavior changes. `skip_specs: true` is set in `.openspec.yaml`.

### Modified Capabilities

None. The existing `invoice-export` spec (including its Modern Accent header requirement) describes behavior this change preserves exactly.

## Impact

- Code: `src/InvoicingApp/Reports/InvoiceReport.cs` split into ~6 files. No API, caller, or test changes — `InvoiceListView`, `SettingsView`, and tests keep calling the same static methods.
- Dependencies: none. Data/schema: none.
