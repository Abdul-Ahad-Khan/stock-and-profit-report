namespace SellerReport.Rules;

/// <summary>Listed in the order they appear on the action list, most urgent first.</summary>
public enum ActionStatus { OrderNow, OrderSoon, TooMuchStock, NoSales, TooNew, Ok }

/// <summary>One row of the action list. A value is empty when it would only mislead.</summary>
public record ActionRow
{
    public required Product Product { get; init; }
    public required Stock Stock { get; init; }
    public required ActionStatus Status { get; init; }
    public required string Why { get; init; }
    public decimal? SalesPerDay { get; init; }
    public decimal? ReorderLevel { get; init; }
    public DateOnly? LastDayReadyToSell { get; init; }
    public DateOnly? LastDayWithArrivals { get; init; }
    public DateOnly? OrderBy { get; init; }
    public int? Quantity { get; init; }
}

public static class ActionRules
{
    /// <summary>Dates further away than this are shown as this, because they mean "years" and nothing more.</summary>
    private const int FurthestDays = 3650;

    /// <summary>Picks the status. The checks run in this order, and the first match wins.</summary>
    public static ActionRow Decide(Product product, Stock stock, RecentSales sales, Settings settings)
    {
        var row = new ActionRow
        {
            Product = product, Stock = stock, Status = ActionStatus.NoSales, Why = NoSalesText(settings)
        };

        var daysOnSale = sales.FirstSale is { } first
            ? settings.ReportDate.DayNumber - first.DayNumber + 1
            : (int?)null;

        if (daysOnSale < settings.MinimumDaysOnSale)
            return row with
            {
                Status = ActionStatus.TooNew,
                Why = $"On sale for {Count(daysOnSale.Value, "day")}. Sales need {settings.MinimumDaysOnSale} days before they can be trusted."
            };

        if (daysOnSale is null || sales.Units == 0)
            return row;

        var units = sales.Units;
        var days = Math.Min(daysOnSale.Value, settings.SalesDays);
        var total = stock.Total;
        var level = ReorderRules.ReorderLevel(units, days, product.SupplierDays, settings.SafetyDays);

        row = row with
        {
            SalesPerDay = (decimal)units / days,
            ReorderLevel = level,
            LastDayReadyToSell = LastDay(settings.ReportDate, stock.ReadyToSell, units, days),
            LastDayWithArrivals = LastDay(settings.ReportDate, total, units, days)
        };

        // "Order now" and "Order soon" come first. A slow supplier can mean ordering soon even with 180 days
        // of stock. This stays a sum and not a date, because years of stock would run past the calendar.
        var leadDays = product.SupplierDays + settings.SafetyDays;
        var orderIsFarOff = (decimal)total * days >= (decimal)units * (leadDays + settings.OrderSoonDays + 1);
        var tooMuch = (decimal)total * days > (decimal)units * settings.TooMuchStockDays;
        if (orderIsFarOff && tooMuch)
            return row with
            {
                Status = ActionStatus.TooMuchStock,
                Why = $"More than {settings.TooMuchStockDays} days of stock. Hold off on new orders."
            };

        var orderBy = ReorderRules.OrderByDate(
            settings.ReportDate, total, units, days, product.SupplierDays, settings.SafetyDays);
        var quantity = ReorderRules.Quantity(
            total, units, days, product.SupplierDays, settings.SafetyDays, settings.DaysToCover, product.CartonSize);
        var daysLeft = orderBy.DayNumber - settings.ReportDate.DayNumber;
        row = row with { OrderBy = orderBy };

        if (total <= level)
            return row with
            {
                Status = ActionStatus.OrderNow,
                Quantity = quantity,
                Why = daysLeft == 0 ? "Order today." : $"Should have been ordered {Count(-daysLeft, "day")} ago."
            };

        if (daysLeft <= settings.OrderSoonDays)
            return row with
            {
                Status = ActionStatus.OrderSoon,
                Quantity = quantity,
                Why = daysLeft == 0 ? "Order today." : $"Order within {Count(daysLeft, "day")}."
            };

        return row with { Status = ActionStatus.Ok, Why = $"Next order is {Count(daysLeft, "day")} away." };
    }

    public static string Label(ActionStatus status) => status switch
    {
        ActionStatus.OrderNow => "Order now",
        ActionStatus.OrderSoon => "Order soon",
        ActionStatus.TooMuchStock => "Too much stock",
        ActionStatus.NoSales => "No sales",
        ActionStatus.TooNew => "Too new",
        _ => "OK"
    };

    private static DateOnly LastDay(DateOnly reportDate, int stock, int units, int days) =>
        reportDate.AddDays((int)Math.Min(FurthestDays, Math.Floor((decimal)stock * days / units)));

    private static string NoSalesText(Settings settings) => $"Nothing sold in the last {settings.SalesDays} days.";

    private static string Count(int number, string word) => number == 1 ? $"1 {word}" : $"{number} {word}s";
}
