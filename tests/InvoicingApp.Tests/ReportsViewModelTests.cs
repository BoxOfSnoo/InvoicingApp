using System.Collections.Generic;
using System.IO;
using System.Linq;
using InvoicingApp.Core;
using InvoicingApp.Core.ViewModels;
using Xunit;

namespace InvoicingApp.Tests;

public class ReportsViewModelTests
{
    private sealed class FakeReport(string title, ReportResult result) : IReport
    {
        public string Title { get; } = title;
        public IReadOnlyList<ReportFilterDescriptor> Filters { get; } =
            [new("year", "Year", []), new("customer", "Customer", ["Acme"])];
        public int RunCalls;
        public IReadOnlyDictionary<string, string?>? LastValues;

        public ReportResult Run(IReadOnlyDictionary<string, string?> values)
        {
            RunCalls++;
            LastValues = values;
            return result;
        }

        public void WritePdf(ReportResult result, string path) { }
    }

    private static ReportResult Result(params IReadOnlyList<object>[] rows) => new(
        "Fake", [new("A", false), new("B", true)], rows);

    [Fact]
    public void Ctor_SelectsFirstReportAndRunsIt()
    {
        var vm = new ReportsViewModel([new FakeReport("One", Result(["a", 1m])), new FakeReport("Two", Result())]);

        Assert.Equal(2, vm.Reports.Count);
        Assert.Equal("One", vm.SelectedReport!.Title);
        Assert.NotNull(vm.LastResult);
        Assert.Single(vm.PreviewRows);
        Assert.Equal(CurrencyText.Format(1m), vm.PreviewRows[0][1]);   // money shown as currency, matching the exports
    }

    [Fact]
    public void RunReport_PassesOnlySetFilters()
    {
        var fake = new FakeReport("One", Result());
        var vm = new ReportsViewModel([fake]);
        vm.FilterItems[0].Value = "2026";

        vm.RunReportCommand.Execute(null);

        Assert.Equal("2026", fake.LastValues!["year"]);
        Assert.False(fake.LastValues.ContainsKey("customer"));
    }

    [Fact]
    public void RunReport_EmptyResultYieldsZeroRows()
    {
        var vm = new ReportsViewModel([new FakeReport("One", Result())]);

        Assert.Empty(vm.PreviewRows);
        Assert.Equal(2, vm.PreviewColumns.Count);   // headers still known for export
    }

    [Fact]
    public void DefaultFileName_AppendsSetFilterValues()
    {
        var vm = new ReportsViewModel([new FakeReport("Year End", Result())]);
        vm.FilterItems[0].Value = "2026";
        vm.FilterItems[1].Value = "Acme";

        Assert.Equal("Year End - 2026 - Acme", vm.DefaultFileName);
    }

    [Fact]
    public void ChangingReport_RebuildsFiltersAndReruns()
    {
        var one = new FakeReport("One", Result(["a", 1m]));
        var two = new FakeReport("Two", Result());
        var vm = new ReportsViewModel([one, two]);
        vm.FilterItems[0].Value = "2026";

        vm.SelectedReport = two;

        Assert.Empty(vm.FilterItems[0].Value ?? "");
        Assert.Equal(1, two.RunCalls);   // run on selection change; ctor ran "one" instead
        Assert.Equal(1, one.RunCalls);
    }

    [Fact]
    public void SelectingReportsNavItem_RerunsReport()
    {
        var fake = new FakeReport("One", Result());
        var reports = new ReportsViewModel([fake]);
        var invoices = new InvoiceListViewModel(
            new Fakes.FakeInvoiceRepository(new Fakes.FakeCustomerRepository(), new Fakes.FakeTaxRepository()),
            new Fakes.FakeCustomerRepository(), new FakeBusinessProfileRepository(),
            new Fakes.FakeTaxRepository(), new Fakes.FakeSolidtimeConnector(),
            new Fakes.FakeSettingsRepository());
        var mw = new MainWindowViewModel(invoices, reports, null!, null!, null!);

        mw.SelectedNavItem = mw.NavItems[1];   // Reports

        Assert.Equal(2, fake.RunCalls);   // once in ReportsViewModel ctor, once on nav
    }
}
