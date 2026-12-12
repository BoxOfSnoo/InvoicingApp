# Tasks

## 1. Baseline capture

- [x] 1.1 Run `dotnet test --filter "FullyQualifiedName~RenderThemePng"` and copy the generated `theme-*.png` files from `%TEMP%` into a baseline folder (e.g. `%TEMP%\invoice-theme-baseline`); verify 5 PNGs exist, one per theme in `AppSettings.InvoiceThemes`.

## 2. Split themes into partial files

- [x] 2.1 Move each `Compose*` method (plus `ElegantBoutiqueFooterLines`) into its own partial-class file — `InvoiceReport.ClassicMinimal.cs`, `InvoiceReport.ModernAccent.cs`, `InvoiceReport.ElegantBoutique.cs`, `InvoiceReport.BoldStatement.cs`, `InvoiceReport.CompactPro.cs`; the main `InvoiceReport.cs` keeps the public API, the `Build` theme switch, and shared helpers; verify `dotnet build src/InvoicingApp` succeeds.
- [x] 2.2 Run the full test suite; verify all tests pass and the regenerated theme PNGs are byte-identical to the 1.1 baseline.

## 3. Extract shared helpers

- [x] 3.1 Extract the colored header band (name/address left, invoice number right) shared by Modern Accent and Bold Statement into one parameterized helper; verify build, full test suite, and PNG identity vs baseline.
- [x] 3.2 Extract the billed-to items (label, name, address, email) into a shared helper used by all themes, keeping per-theme layout; verify build, full test suite, and PNG identity vs baseline.
- [x] 3.3 Fold the grand-total row styling into the existing totals helper so themes only pass style parameters; verify build, full test suite, and PNG identity vs baseline.
- [x] 3.4 Integration check: full test suite plus a final PNG comparison against the 1.1 baseline; verify all identical and no theme's output drifted.
