# Tasks

## 1. New-record bars (invoice + customer)

- [x] 1.1 InvoiceListView.axaml: replace the "New Invoice" Button with a full-width shaded rounded Border ("New Invoice" label centered, CornerRadius 6, background #14808080) docked above the list; code-behind PointerPressed executes `NewCommand` (add `OnNewInvoiceBarPressed` in InvoiceListView.axaml.cs). Verify: build succeeds, clicking the bar starts a draft like the old button.
- [x] 1.2 CustomerListView.axaml: wrap the customer list column in a DockPanel with the same styled "New Customer" bar above the ListBox; execute `NewCommand` from code-behind click. Verify: build succeeds, clicking the bar clears the editor for a new customer and no system-style button remains in the form panel.

## 2. Invoice editor fields

- [x] 2.1 InvoiceListViewModel: replace `DateText` string with `[ObservableProperty] DateTime InvoiceDate` (default today, set from the draft's `InvoiceDate.ToDateTime(time)` on selection, reset on new draft); `TryGetDate` returns `DateOnly.FromDateTime(InvoiceDate)` and the parse-error status branch is removed. Verify: existing tests updated (ReportsViewModelTests line 101 unaffected; any DateText tests updated), full InvoiceListViewModel tests pass.
- [x] 2.2 InvoiceListView.axaml: replace the date TextBox with `DatePicker SelectedDate="{Binding InvoiceDate}"` and drop the "(YYYY-MM-DD)" hint label; set `MinWidth="700"` on the customer ComboBox. Verify: build succeeds, picker shows today for a new draft and the stored date for a selected draft, saving stores the picked date; dropdown visibly wider.

## 3. PDF themes

- [x] 3.1 InvoiceReport.ComposeModernAccent: header band shows business address beneath the name (white, smaller size). Verify: theme PNG preview / rendered PDF shows address in the band.
- [x] 3.2 InvoiceReport.ComposeElegantBoutique: print each entry of `data.RegistrationLines` in the centered footer block before "Thank you for your business." Verify: new/updated test asserts a registration string appears in Elegant Boutique output (existing ReportFramework test patterns), full ReportFramework tests pass.

## 4. Integration check

- [x] 4.1 Full test suite passes except the 3 known pre-existing failures (CustomerListViewModelTests.SelectingCustomer_PopulatesEditFieldsAndChecks, ReportsViewModelTests.Ctor_SelectsFirstReportAndRunsIt, ReportFrameworkTests.WriteExcel_WritesTitleHeadersMoneyAndBoldTotals); publish Debug to builds/Debug and manually check both screens and a Modern Accent + Elegant Boutique PDF.

## Workflow follow-up

- Archive the change after the project's review requirements are satisfied.
- Verify the archived result.
