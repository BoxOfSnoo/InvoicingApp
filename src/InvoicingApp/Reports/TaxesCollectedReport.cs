using System;
using System.Collections.Generic;
using System.Linq;
using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

/// <summary>Tax amounts actually issued per invoice (snapshot at finalization),
/// with an optional customer / year filter and a totals row.
/// One Tax/Amount column pair per distinct tax name in the result, in first-appearance order.</summary>
public sealed class TaxesCollectedReport : IReport
{
    private readonly IInvoiceRepository _invoices;
    private readonly ICustomerRepository _customers;
    private readonly ITaxRepository _taxes;

    public TaxesCollectedReport(IInvoiceRepository invoices, ICustomerRepository customers, ITaxRepository taxes)
    {
        _invoices = invoices;
        _customers = customers;
        _taxes = taxes;
    }

    public string Title => "Taxes Collected";

    /// <summary>Built per access: the customer list must reflect customers added since startup.</summary>
    public IReadOnlyList<ReportFilterDescriptor> Filters =>
    [
        new("customer", "Customer", _customers.GetAll().Select(c => c.Name).ToList()),
        new("year", "Year", []),
    ];

    public ReportResult Run(IReadOnlyDictionary<string, string?> values)
    {
        var customer = values.GetValueOrDefault("customer") ?? "";
        var year = values.GetValueOrDefault("year") ?? "";
        var customersById = _customers.GetAll().ToDictionary(c => c.Id);
        var definitions = _taxes.GetAll();

        var selected = _invoices.GetAll()
            // Only issued invoices carry a tax snapshot; drafts would leak live customer taxes.
            .Where(i => i.Status != InvoiceStatus.Draft)
            .OrderBy(i => i.InvoiceDate)
            .Where(i => customer == "" || customersById[i.CustomerId].Name == customer)
            .Where(i => year == "" || i.InvoiceDate.Year.ToString() == year)
            .ToList();

        // Column pairs: one per distinct tax name, in first-appearance order.
        var taxNames = new List<string>();
        var totalsPerInvoice = new Dictionary<Invoice, InvoiceTotals>();
        foreach (var invoice in selected)
        {
            var totals = InvoiceTotalsCalculator.Calculate(invoice, customersById.GetValueOrDefault(invoice.CustomerId), definitions);
            totalsPerInvoice[invoice] = totals;
            foreach (var tax in totals.Taxes)
                if (!taxNames.Contains(tax.Name))
                    taxNames.Add(tax.Name);
        }

        var columns = new List<ReportColumn>
        {
            new("Number", false),
            new("Date", false),
            new("Customer", false),
        };
        foreach (var name in taxNames)
        {
            columns.Add(new(name, false));
            columns.Add(new($"{name} amount", true));
        }

        var rows = new List<IReadOnlyList<object>>();
        foreach (var invoice in selected)
        {
            var customerOf = customersById[invoice.CustomerId];
            var row = new List<object>
            {
                invoice.Number ?? "",
                invoice.InvoiceDate.ToString("yyyy-MM-dd"),
                customerOf.Name,
            };
            var amounts = totalsPerInvoice[invoice].Taxes.GroupBy(t => t.Name).ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));
            foreach (var name in taxNames)
            {
                var has = amounts.TryGetValue(name, out var amount);
                row.Add(has ? name : "");
                row.Add(has ? amount : 0m);
            }

            rows.Add(row);
        }

        // Totals row: sums of each amount column.
        var totalsRow = new List<object> { "Total", "", "" };
        for (int c = 3; c < columns.Count; c++)
        {
            if (columns[c].IsMoney)
                totalsRow.Add(rows.Sum(r => (decimal)r[c]));
            else
                totalsRow.Add("");
        }

        rows.Add(totalsRow);

        return new ReportResult(Title, columns, rows, HasTotalsRow: true);
    }

    public void WritePdf(ReportResult result, string path)
    {
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Content().PaddingVertical(14).Column(column =>
                {
                    column.Spacing(10);
                    column.Item().Text(result.Title).FontSize(16).Bold();

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(90);   // Number
                            columns.ConstantColumn(80);    // Date
                            columns.RelativeColumn();      // Customer
                            foreach (var col in result.Columns.Skip(3))
                                columns.ConstantColumn(col.IsMoney ? 90 : 70);
                        });
                        table.Header(header =>
                        {
                            foreach (var col in result.Columns)
                            {
                                IContainer cell = header.Cell();
                                if (col.IsMoney) cell = cell.AlignRight();
                                cell.Text(col.Header).Bold();
                            }
                        });
                        foreach (var cells in result.Rows)
                        {
                            var isTotals = result.HasTotalsRow && ReferenceEquals(cells, result.Rows[^1]);
                            for (int c = 0; c < result.Columns.Count; c++)
                            {
                                var value = c < cells.Count ? cells[c] : "";
                                var text = result.Columns[c].IsMoney
                                    ? table.Cell().AlignRight().Text(value is decimal money
                                        ? CurrencyText.Format(money)
                                        : value.ToString() ?? "")
                                    : table.Cell().Text(value.ToString() ?? "");
                                if (isTotals) text = text.Bold();
                            }
                        }
                    });
                });
            });
        }).GeneratePdf(path);
    }
}
