using System.Globalization;
using ClosedXML.Excel;
using InvoicingApp.Core;

namespace InvoicingApp.Exports;

public static class InvoiceExcelReport
{
    public static void Generate(InvoiceDocumentData data, string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Invoice");
        int row = 1;

        void Cell(int column, string text) => sheet.Cell(row, column).Value = text;
        void Money(int column, decimal value)
        {
            var cell = sheet.Cell(row, column);
            cell.Value = value;
            cell.Style.NumberFormat.Format = "0.00";
        }

        Cell(1, data.Profile.Name); row++;
        Cell(1, data.Profile.Address); row++;
        Cell(1, $"{data.Profile.Email}  {data.Profile.Phone}"); row += 2;

        Cell(1, "Invoice"); Cell(2, data.Invoice.Number ?? "(draft)"); row++;
        Cell(1, "Date"); Cell(2, data.Invoice.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); row++;
        if (data.Invoice.PaymentDate is { } paid)
        {
            Cell(1, "Paid"); Cell(2, paid.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); row++;
        }
        row++;

        Cell(1, "Billed to"); Cell(2, data.Customer.Name); row++;
        Cell(1, "Address"); Cell(2, data.Customer.Address); row++;
        Cell(1, "Email"); Cell(2, data.Customer.Email); row += 2;

        Cell(1, "Description"); Cell(2, "Qty"); Cell(3, "Unit price"); Cell(4, "Total"); row++;
        foreach (var computed in InvoiceLineHierarchy.Compute(data.Invoice.Lines))
        {
            var line = computed.Line;
            if (line.Level > 0)
            {
                // Child line: rolled into its summary line, so no total of its own.
                var cell = sheet.Cell(row, 1);
                cell.Value = line.Description;
                cell.Style.Font.FontSize = 9;
                cell.Style.Font.Italic = true;
                cell.Style.Font.FontColor = XLColor.Gray;
                cell.Style.Alignment.Indent = line.Level;
                var quantity = sheet.Cell(row, 2);
                quantity.Value = computed.Quantity;
                quantity.Style.Font.Italic = true;
                quantity.Style.Font.FontColor = XLColor.Gray;
                Money(3, computed.UnitPrice);
                sheet.Cell(row, 3).Style.Font.Italic = true;
                sheet.Cell(row, 3).Style.Font.FontColor = XLColor.Gray;
                row++;
                continue;
            }
            Cell(1, line.Description);
            var mainQuantity = sheet.Cell(row, 2); mainQuantity.Value = line.Quantity;
            Money(3, computed.UnitPrice);
            Money(4, computed.Total);
            row++;
        }
        row++;

        Cell(3, "Subtotal"); Money(4, data.Totals.Subtotal); row++;
        foreach (var tax in data.Totals.Taxes)
        {
            Cell(3, InvoiceDocumentData.TaxLabel(tax)); Money(4, tax.Amount); row++;
        }
        Cell(3, "Total"); Money(4, data.Totals.GrandTotal); row += 2;

        if (data.Invoice.Notes != "") { Cell(1, "Notes"); Cell(2, data.Invoice.Notes); row++; }
        if (data.PaymentTermsText != "") { Cell(1, "Payment terms"); Cell(2, data.PaymentTermsText); row++; }

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
    }
}
