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
            cell.Style.NumberFormat.Format = CurrencyText.ExcelCurrencyFormat;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        void Number(int column, decimal value)
        {
            var cell = sheet.Cell(row, column);
            cell.Value = value;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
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

        Cell(1, "Description"); Cell(2, "Qty"); Cell(3, "Unit price"); Cell(4, "Total");
        // Numeric column headers right-align to match their contents.
        for (int column = 2; column <= 4; column++)
            sheet.Cell(row, column).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        row++;
        foreach (var computed in InvoiceLineHierarchy.Compute(data.Invoice.Lines))
        {
            var line = computed.Line;
            if (line.Kind == LineKind.Note)
            {
                // Comment line: descriptive only, no amounts.
                var cell = sheet.Cell(row, 1);
                cell.Value = line.Description;
                cell.Style.Font.Italic = true;
                cell.Style.Font.FontColor = XLColor.Gray;
                row++;
                continue;
            }

            if (line.Kind == LineKind.Subtotal)
            {
                // Running subtotal display: overlined label + amount, never affects the totals.
                var label = sheet.Cell(row, 3);
                label.Value = line.Description == "" ? "Subtotal" : line.Description;
                label.Style.Font.Bold = true;
                label.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                label.Style.Border.TopBorder = XLBorderStyleValues.Thin;
                var amount = sheet.Cell(row, 4);
                amount.Value = computed.Total;
                amount.Style.Font.Bold = true;
                amount.Style.NumberFormat.Format = CurrencyText.ExcelCurrencyFormat;
                amount.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                amount.Style.Border.TopBorder = XLBorderStyleValues.Thin;
                row++;
                continue;
            }

            if (computed.Level > 0)
            {
                // Child line: rolled into its summary line, so no total of its own.
                var cell = sheet.Cell(row, 1);
                cell.Value = line.DisplayText;
                cell.Style.Font.FontSize = 9;
                cell.Style.Font.Italic = true;
                cell.Style.Font.FontColor = XLColor.Gray;
                cell.Style.Alignment.Indent = computed.Level;
                var quantity = sheet.Cell(row, 2);
                quantity.Value = computed.Quantity;
                quantity.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                quantity.Style.Font.Italic = true;
                quantity.Style.Font.FontColor = XLColor.Gray;
                // Child rows hide the rate: the summary line's blended price represents it.
                row++;
                continue;
            }

            Cell(1, line.DisplayText);
            // Rolled-up quantity: a summary line's raw qty is only its own share, not the group's.
            Number(2, computed.Quantity);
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

        if (data.RegistrationLines.Count > 0) { Cell(1, string.Join("; ", data.RegistrationLines)); row++; }

        if (data.Invoice.Notes != "") { Cell(1, "Notes"); Cell(2, data.Invoice.Notes); row++; }

        if (data.PaymentTermsText != "") { Cell(1, "Payment terms"); Cell(2, data.PaymentTermsText); row++; }

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
    }
}
