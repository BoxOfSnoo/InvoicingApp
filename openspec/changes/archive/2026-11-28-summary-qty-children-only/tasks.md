# Tasks

## 1. Compute rule

- [x] 1.1 In `InvoiceLineHierarchy.RollUp`, start the rolled-up quantity at 0 instead of the summary's own, and update the class-level doc comment to state that summaries total from children only — verify `InvoiceTotalsCalculatorTests` summary cases pass after updating their expected values
- [x] 1.2 Update `InvoiceExcelReportTests`: the "own qty plus children (1 + 2 + 3 = 6)" case now expects children-only (2 + 3 = 5) — verify the export test passes

## 2. Demote transfer

- [x] 2.1 In `InvoiceListViewModel.DemoteLine`, when the demoted line's quantity is 0 and the line above has quantity > 0, copy that quantity onto the demoted line and zero the parent's — verify a new view-model test covering the transfer-on-demote and demote-with-existing-qty scenarios (spec: "Transfer on demote keeps the visible amount", "Demoting a line that already has quantity") passes

## 3. Integration check

- [x] 3.1 Run the full test suite (`dotnet test`) and confirm Solidtime and end-to-end tests pass unchanged, since Solidtime summaries already carry quantity 0
