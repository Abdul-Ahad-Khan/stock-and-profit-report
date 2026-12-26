using ClosedXML.Excel;
using SellerReport.Rules;

namespace SellerReport.Output;

/// <summary>Writes the three-sheet Excel file.</summary>
public static class ExcelReport
{
    private const string DateFormat = "ddd, mmm d, yyyy";
    private const string MoneyFormat = "#,##0.00";

    private static readonly XLColor HeaderFill = XLColor.FromHtml("#1F3A4D");
    private static readonly XLColor RowLine = XLColor.FromHtml("#E1E5E8");
    private static readonly XLColor WeekLine = XLColor.FromHtml("#7D8C97");
    private static readonly XLColor OrderNowFill = XLColor.FromHtml("#F8D7DA");
    private static readonly XLColor OrderNowText = XLColor.FromHtml("#9C1C28");

    public static void Write(string path, Report report, Settings settings)
    {
        using var workbook = new XLWorkbook();
        workbook.Style.Font.FontName = "Calibri";
        workbook.Style.Font.FontSize = 11;

        ActionList(workbook.AddWorksheet("Action list"), report.Actions);
        WeeklyProfit(workbook.AddWorksheet("Weekly profit"), report.Profits);
        HowItWorks(workbook.AddWorksheet("How it's worked out"), settings);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        workbook.SaveAs(path);
    }

    private static void ActionList(IXLWorksheet sheet, List<ActionRow> actions)
    {
        Header(sheet,
            ("Status", 15), ("Product code", 22), ("Product", 28), ("Order by", 18), ("Quantity to order", 12),
            ("Why", 48), ("Ready to sell", 11), ("On its way", 11), ("Sales per day", 11), ("Reorder level", 11),
            ("Last day with stock, nothing arriving", 20), ("Last day with stock, once arrivals land", 20));

        var row = 2;
        foreach (var action in actions)
        {
            sheet.Cell(row, 1).Value = ActionRules.Label(action.Status);
            sheet.Cell(row, 2).Value = action.Product.Sku;
            sheet.Cell(row, 3).Value = action.Product.Name;
            Date(sheet.Cell(row, 4), action.OrderBy);
            sheet.Cell(row, 5).Value = action.Quantity;
            sheet.Cell(row, 6).Value = action.Why;
            sheet.Cell(row, 7).Value = action.Stock.ReadyToSell;
            sheet.Cell(row, 8).Value = action.Stock.OnItsWay;
            sheet.Cell(row, 9).Value = action.SalesPerDay;
            sheet.Cell(row, 10).Value = action.ReorderLevel;
            Date(sheet.Cell(row, 11), action.LastDayReadyToSell);
            Date(sheet.Cell(row, 12), action.LastDayWithArrivals);

            if (action.Status == ActionStatus.OrderNow)
            {
                sheet.Cell(row, 1).Style.Fill.BackgroundColor = OrderNowFill;
                sheet.Cell(row, 1).Style.Font.FontColor = OrderNowText;
                sheet.Cell(row, 1).Style.Font.Bold = true;
            }
            row++;
        }

        var lastRow = row - 1;
        sheet.Range(2, 5, lastRow, 5).Style.NumberFormat.Format = "#,##0";
        sheet.Range(2, 7, lastRow, 8).Style.NumberFormat.Format = "#,##0";
        sheet.Range(2, 9, lastRow, 10).Style.NumberFormat.Format = "#,##0.0";
        Finish(sheet, lastRow, 12, freezeColumns: 3);
        NumberColumns(sheet, lastRow, 5, 7, 8, 9, 10);
        sheet.Range(1, 11, lastRow, 12).Style.Alignment.Indent = 1;
    }

    private static void WeeklyProfit(IXLWorksheet sheet, List<ProfitRow> profits)
    {
        Header(sheet,
            ("Week from", 18), ("Week to", 18), ("Product code", 22), ("Product", 28), ("Units", 9), ("Sales ($)", 13),
            ("Discounts ($)", 13), ("Fees ($)", 13), ("Product cost ($)", 13), ("Profit ($)", 13),
            ("Profit, % of sales", 12), ("Note", 36));

        var row = 2;
        foreach (var profit in profits)
        {
            Date(sheet.Cell(row, 1), profit.WeekStart);
            Date(sheet.Cell(row, 2), profit.WeekEnd);
            sheet.Cell(row, 3).Value = profit.Product.Sku;
            sheet.Cell(row, 4).Value = profit.Product.Name;
            sheet.Cell(row, 5).Value = profit.Units;
            sheet.Cell(row, 6).Value = profit.Sales;
            sheet.Cell(row, 7).Value = profit.Discounts;
            sheet.Cell(row, 8).Value = profit.FeeTotal;
            sheet.Cell(row, 9).Value = profit.CostTotal;
            sheet.Cell(row, 10).Value = profit.Profit;
            sheet.Cell(row, 11).Value = profit.Margin;
            sheet.Cell(row, 12).Value = profit.Note;
            row++;
        }

        var lastRow = row - 1;
        sheet.Range(2, 5, lastRow, 5).Style.NumberFormat.Format = "#,##0";
        sheet.Range(2, 6, lastRow, 10).Style.NumberFormat.Format = MoneyFormat;
        sheet.Range(2, 11, lastRow, 11).Style.NumberFormat.Format = "0.0%";
        sheet.Range(2, 10, lastRow, 10).Style.Font.Bold = true;
        Finish(sheet, lastRow, 12, freezeColumns: 0);
        NumberColumns(sheet, lastRow, 5, 6, 7, 8, 9, 10, 11);

        // A darker line between one week and the next.
        for (var next = 3; next <= lastRow; next++)
            if (!sheet.Cell(next, 1).Value.Equals(sheet.Cell(next - 1, 1).Value))
                Line(sheet.Range(next, 1, next, 12), WeekLine);
    }

    private static void HowItWorks(IXLWorksheet sheet, Settings settings)
    {
        Header(sheet, ("What", 30), ("How it's worked out", 105));
        var s = settings;

        (string What, string How)[] rows =
        [
            ("About this file", "Sample project on made-up data. Not connected to, endorsed by or affiliated with Amazon."),
            ("Report date", s.ReportDate.ToString("MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture)),
            ("Orders covered", $"{s.DaysOfOrders} days, ending on the report date. Cancelled orders are left out everywhere."),
            ("", ""),
            ("Sales per day", $"Units sold in the last {s.SalesDays} days ÷ {s.SalesDays}. A product on sale for {s.MinimumDaysOnSale} to {s.SalesDays - 1} days is divided by those days instead."),
            ("Watch out for", "Days without stock make sales per day too low, because nothing could be sold. Check a product that ran out recently before you order."),
            ("", "The quantity can be too high for a product that will run out before the new order arrives, because it counts sales that can't happen."),
            ("Total stock", "Ready to sell + on its way (shipped and being received)."),
            ("Last day with stock", "Report date + stock ÷ sales per day, rounded down to full days. One column counts only what is ready to sell, the other adds what is on its way."),
            ("Reorder level", $"Sales per day × (supplier days + {s.SafetyDays} safety days). Order when total stock falls to this level."),
            ("Order by", "Report date + (total stock − reorder level) ÷ sales per day, rounded down. A date in the past means the order is late."),
            ("Quantity to order", $"Sales per day × (supplier days + {s.SafetyDays} safety days + {s.DaysToCover} days to cover) − total stock, rounded up to full cartons. Shown only for \"Order now\" and \"Order soon\", as if you order on the report date."),
            ("", ""),
            ("Status", "Checked in this order. The first one that fits is used."),
            ("Too new", $"Fewer than {s.MinimumDaysOnSale} days since the first sale."),
            ("No sales", $"0 units in {s.SalesDays} days."),
            ("Order now", "Total stock is at or below the reorder level."),
            ("Order soon", $"The order-by date is within {s.OrderSoonDays} days."),
            ("Too much stock", $"More than {s.TooMuchStockDays} days of stock."),
            ("OK", "Everything else."),
            ("", ""),
            ("Weekly profit", "Sales − discounts − fees − product cost, Monday to Sunday."),
            ("Fees", "The selling fee and the delivery fee for one unit × units sold. They are the estimates on the report date, used for every week."),
            ("Product cost", "The seller's own cost for one unit × units sold."),
            ("Cost missing", "The seller hasn't given a cost, so cost and profit stay empty. A profit without its cost would look too high."),
            ("Loses money", "Profit is below 0 for that week. The reorder advice doesn't look at profit, so check this before you order more."),
            ("Profit, % of sales", "Profit ÷ sales after discounts."),
            ("", ""),
            ("Not included", "Advertising, storage fees, returns, shipping to Amazon, tax and other countries. Real profit will be lower."),
            ("Dates", "Used as they are written in the order file. A real report needs the store's time zone agreed first.")
        ];

        var row = 2;
        foreach (var (what, how) in rows)
        {
            sheet.Cell(row, 1).Value = what;
            sheet.Cell(row, 1).Style.Font.Bold = true;
            sheet.Cell(row, 2).Value = how;
            sheet.Cell(row, 2).Style.Alignment.WrapText = true;

            // Row heights are set here because not every program works them out for wrapped text.
            if (how.Length > 128)
                sheet.Row(row).Height = 32;
            row++;
        }
        sheet.Range(2, 1, row - 1, 2).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        sheet.SheetView.FreezeRows(1);
        PrintSetup(sheet);
    }

    private static void Header(IXLWorksheet sheet, params (string Title, double Width)[] columns)
    {
        for (var i = 0; i < columns.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = columns[i].Title;
            sheet.Column(i + 1).Width = columns[i].Width;
        }
        var header = sheet.Range(1, 1, 1, columns.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = HeaderFill;
        header.Style.Alignment.WrapText = true;
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
    }

    private static void Finish(IXLWorksheet sheet, int lastRow, int lastColumn, int freezeColumns)
    {
        sheet.Row(1).Height = 48;
        sheet.SheetView.Freeze(1, freezeColumns);
        sheet.Range(1, 1, lastRow, lastColumn).SetAutoFilter();
        for (var row = 2; row <= lastRow; row++)
        {
            sheet.Row(row).Height = 19;
            var cells = sheet.Range(row, 1, row, lastColumn);
            cells.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            if (row > 2)
                Line(cells, RowLine);
        }
        PrintSetup(sheet);
    }

    private static void Line(IXLRange cells, XLColor color)
    {
        cells.Style.Border.TopBorder = XLBorderStyleValues.Thin;
        cells.Style.Border.TopBorderColor = color;
    }

    /// <summary>Numbers sit on the right, headings included, with a little room before the next column.</summary>
    private static void NumberColumns(IXLWorksheet sheet, int lastRow, params int[] columns)
    {
        foreach (var column in columns)
        {
            var cells = sheet.Range(1, column, lastRow, column);
            cells.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            cells.Style.Alignment.Indent = 1;
        }
    }

    private static void PrintSetup(IXLWorksheet sheet)
    {
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.FitToPages(1, 0);
        sheet.PageSetup.SetRowsToRepeatAtTop(1, 1);
    }

    /// <summary>A real Excel date, so sorting and filtering by month work.</summary>
    private static void Date(IXLCell cell, DateOnly? date)
    {
        if (date is { } day)
            cell.Value = day.ToDateTime(TimeOnly.MinValue);
        cell.Style.DateFormat.Format = DateFormat;
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
    }
}
