# Tasks

## 1. Report framework

- [x] 1.1 Add `Reports.cs` to InvoicingApp.Core (ReportColumn, ReportResult, ReportFilterDescriptor, IReport) and `ReportFileWriters` (ClosedXML Excel + CsvHelper CSV, money cells numeric/`0.00` in Excel, `N2` in CSV, bold totals row in Excel); verify writer unit tests pass against a known ReportResult
- [x] 1.2 Add `Avalonia.Controls.DataGrid` package + DataGrid theme include in App.axaml; verify app still builds

## 2. Reports

- [x] 2.1 Implement `InvoiceListingReport` in `src/InvoicingApp/Reports/` (columns: number, date, customer, status, total; filters: customer/year/status; ordered by date; totals via InvoiceTotalsCalculator with snapshot fallback) including its editable single QuestPDF class in `WritePdf`; verify Run + PDF smoke tests pass (filtering by customer/year/status, ordering, PDF >1000 bytes with %PDF header)
- [x] 2.2 Implement `TaxesCollectedReport` (per-invoice snapshot tax labels + amounts, totals row; filters: customer/year; HST row shows one tax, GST+PST shows both); verify Run test passes with mixed HST/GST+PST invoices and totals row sums every amount

## 3. Reports page

- [x] 3.1 Implement `ReportsViewModel` (report list from DI, selected report, filter values, RunCommand, Rows preview, ExportPdf/Excel/Csv commands) and register reports + VM in AppServices, add Reports nav item; verify VM test passes (report list populated, Run populates rows, empty result yields zero rows)
- [x] 3.2 Implement `ReportsView.axaml(.cs)` (report selector, dynamic filter editors — ComboBox when options, TextBox otherwise, DataGrid preview with columns built in code-behind, export buttons reusing the InvoiceListView save-picker pattern with report-title default filename); verify manual smoke: run both reports, export all three formats, open files

## Workflow follow-up

- Archive the change after review.
