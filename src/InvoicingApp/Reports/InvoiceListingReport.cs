using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using InvoicingApp.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InvoicingApp.Reports;

/// <summary>One report per class: this one lists invoices with an optional
/// customer / year / status filter. Edit WritePdf to restyle the PDF.</summary>
public sealed class InvoiceListingReport : IReport
{
    private readonly IInvoiceRepository _invoices;
    private readonly ICustomerRepository _customers;
    private readonly ITaxRepository _taxes;

    private static readonly IReadOnlyList<ReportColumn> Columns =
    [
        new("Number", false),
        new("Date", false),
        new("Customer", false),
        new("Status", false),
        new("Total", true),
    ];

    public InvoiceListingReport(IInvoiceRepository invoices, ICustomerRepository customers, ITaxRepository taxes)
    {
        _invoices = invoices;
        _customers = customers;
        _taxes = taxes;
    }

    public string Title => "Invoice Listing";

    /// <summary>Built per access: the customer list must reflect customers added since startup.</summary>
    public IReadOnlyList<ReportFilterDescriptor> Filters =>
    [
        new("customer", "Customer", _customers.GetAll().Select(c => c.Name).ToList()),
        new("year", "Year", []),
        new("status", "Status", ["Draft", "Finalized", "Paid"]),
    ];

    public ReportResult Run(IReadOnlyDictionary<string, string?> values)
    {
        var customer = values.GetValueOrDefault("customer") ?? "";
        var year = values.GetValueOrDefault("year") ?? "";
        var status = values.GetValueOrDefault("status") ?? "";
        var customersById = _customers.GetAll().ToDictionary(c => c.Id);
        var definitions = _taxes.GetAll();

        var rows = _invoices.GetAll()
            .OrderBy(i => i.InvoiceDate)
            .Where(i => customer == "" || customersById[i.CustomerId].Name == customer)
            .Where(i => year == "" || i.InvoiceDate.Year.ToString() == year)
            .Where(i => status == "" || i.Status.ToString() == status)
            .Select(i =>
            {
                var customerOf = customersById[i.CustomerId];
                var total = InvoiceTotalsCalculator.Calculate(i, customerOf, definitions).GrandTotal;
                return (IReadOnlyList<object>)
                    [i.Number ?? "(draft)", i.InvoiceDate.ToString("yyyy-MM-dd"), customerOf.Name, i.Status.ToString(), total];
            })
            .ToList();

        return new ReportResult(Title, Columns, rows);
    }

    public void WritePdf(ReportResult result, string path)
    {
        static string Money(decimal value) => value.ToString("N2", CultureInfo.InvariantCulture);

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
                            columns.ConstantColumn(80);  // Date
                            columns.RelativeColumn();     // Customer
                            columns.ConstantColumn(70);   // Status
                            columns.ConstantColumn(90);   // Total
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
                                    ? table.Cell().AlignRight().Text(value is decimal money ? Money(money) : value.ToString() ?? "")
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
