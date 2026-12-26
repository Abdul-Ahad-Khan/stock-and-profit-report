namespace SellerReport.Rules;

/// <summary>One product in one week. Money that can't be known is empty, never 0.</summary>
public record ProfitRow
{
    public required DateOnly WeekStart { get; init; }
    public required Product Product { get; init; }
    public required int Units { get; init; }
    public required decimal Sales { get; init; }
    public required decimal Discounts { get; init; }
    public decimal? FeeTotal { get; init; }
    public decimal? CostTotal { get; init; }
    public decimal? Profit { get; init; }

    /// <summary>Profit as a share of sales after discounts.</summary>
    public decimal? Margin { get; init; }
    public string Note { get; init; } = "";

    public DateOnly WeekEnd => WeekStart.AddDays(6);
}

public static class ProfitRules
{
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>
    /// Sales − discounts − fees − product cost. Pass no sales for a week when nothing sold.
    /// </summary>
    public static ProfitRow Work(Product product, Fees? fees, DateOnly weekStart, WeekSales? week)
    {
        var units = week?.Units ?? 0;
        var sales = week?.Sales ?? 0m;
        var discounts = week?.Discounts ?? 0m;
        var feeTotal = units * fees?.PerUnit;
        var costTotal = units * product.UnitCost;
        var profit = sales - discounts - feeTotal - costTotal;
        var afterDiscounts = sales - discounts;

        return new ProfitRow
        {
            WeekStart = weekStart,
            Product = product,
            Units = units,
            Sales = sales,
            Discounts = discounts,
            FeeTotal = feeTotal,
            CostTotal = costTotal,
            Profit = profit,
            Margin = afterDiscounts > 0 ? profit / afterDiscounts : null,
            Note = product.UnitCost is null ? "Cost missing"
                : fees is null ? "Fees missing"
                : profit < 0 ? "Loses money"
                : ""
        };
    }
}
