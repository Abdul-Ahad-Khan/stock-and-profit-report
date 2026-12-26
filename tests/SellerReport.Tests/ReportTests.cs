using SellerReport.Rules;

namespace SellerReport.Tests;

/// <summary>The nine tests. None of them needs a database.</summary>
public class ReportTests
{
    private static readonly Settings Settings = new() { ReportDate = new DateOnly(2027, 1, 10) };
    private static readonly DateOnly LastMonday = new(2027, 1, 4);

    private static readonly Product Mug = new("SAMPLE-MUG-01", "Mug", UnitCost: 6.40m, SupplierDays: 30, CartonSize: 24);
    private static readonly Fees MugFees = new(Referral: 3.75m, Fulfilment: 4.50m);
    private static readonly Stock MugStock = new(ReadyToSell: 150, OnItsWay: 50);

    [Fact]
    public void The_mug_gives_January_6_and_216_units_and_414_28_profit()
    {
        var orders = MugOrders();

        var action = ActionRules.Decide(Mug, MugStock, SalesTotals.Recent(Mug.Sku, orders, Settings), Settings);
        var profit = ProfitRules.Work(Mug, MugFees, LastMonday, LastWeek(orders));

        Assert.Equal(ActionStatus.OrderNow, action.Status);
        Assert.Equal(6m, action.SalesPerDay);
        Assert.Equal(222m, action.ReorderLevel);
        Assert.Equal(new DateOnly(2027, 1, 6), action.OrderBy);
        Assert.Equal(216, action.Quantity);
        Assert.Equal(new DateOnly(2027, 2, 4), action.LastDayReadyToSell);
        Assert.Equal(new DateOnly(2027, 2, 12), action.LastDayWithArrivals);
        Assert.Equal(414.28m, profit.Profit);
        Assert.Equal(0.402m, Math.Round(profit.Margin!.Value, 3));
    }

    [Fact]
    public void Cancelled_orders_change_nothing()
    {
        var orders = MugOrders();
        var withCancelled = orders
            .Append(Order(Mug.Sku, new DateOnly(2027, 1, 8), quantity: 50, price: 1249.50m, status: "Cancelled"))
            .ToList();

        Assert.Equal(SalesTotals.Recent(Mug.Sku, orders, Settings), SalesTotals.Recent(Mug.Sku, withCancelled, Settings));
        Assert.Equal(SalesTotals.Weekly(orders, Settings), SalesTotals.Weekly(withCancelled, Settings));
    }

    [Fact]
    public void A_product_with_no_sales_says_No_sales()
    {
        var action = ActionRules.Decide(Mug, MugStock, SalesTotals.Recent(Mug.Sku, [], Settings), Settings);

        Assert.Equal(ActionStatus.NoSales, action.Status);
        Assert.Null(action.OrderBy);
        Assert.Null(action.Quantity);
    }

    [Fact]
    public void A_product_with_10_days_of_sales_says_Too_new()
    {
        var sales = new RecentSales(Mug.Sku, Units: 30, FirstSale: new DateOnly(2027, 1, 1));

        Assert.Equal(ActionStatus.TooNew, ActionRules.Decide(Mug, MugStock, sales, Settings).Status);
    }

    [Fact]
    public void Stock_exactly_at_the_reorder_level_says_Order_now()
    {
        // 4 units in 28 days over 28 + 7 days is exactly 5.
        // Rounding sales per day first would give 4.9999 and miss it.
        var product = Mug with { SupplierDays = 28 };
        var sales = new RecentSales(Mug.Sku, Units: 4, FirstSale: Settings.FirstDay);

        var atLevel = ActionRules.Decide(product, new Stock(5, 0), sales, Settings);
        var oneMore = ActionRules.Decide(product, new Stock(6, 0), sales, Settings);

        Assert.Equal(ActionStatus.OrderNow, atLevel.Status);
        Assert.Equal(Settings.ReportDate, atLevel.OrderBy);
        Assert.Equal(ActionStatus.OrderSoon, oneMore.Status);
    }

    [Fact]
    public void A_quantity_that_fills_its_cartons_gets_no_extra_one()
    {
        // 6 a day × 67 days − 210 = 192, which is 8 cartons of 24.
        Assert.Equal(192, ReorderRules.Quantity(
            totalStock: 210, units: 168, days: 28, supplierDays: 30, safetyDays: 7, daysToCover: 30, cartonSize: 24));

        // 1 unit in 28 days over 84 days is 3, which is one carton of 3.
        Assert.Equal(3, ReorderRules.Quantity(
            totalStock: 0, units: 1, days: 28, supplierDays: 47, safetyDays: 7, daysToCover: 30, cartonSize: 3));
    }

    [Fact]
    public void A_product_that_loses_money_shows_a_negative_profit()
    {
        var umbrella = new Product("SAMPLE-UMBRELLA-01", "Umbrella", UnitCost: 8.10m, SupplierDays: 30, CartonSize: 24);
        var week = new WeekSales(umbrella.Sku, LastMonday, Units: 10, Sales: 149.90m, Discounts: 0);

        var profit = ProfitRules.Work(umbrella, new Fees(2.25m, 5.40m), LastMonday, week);

        Assert.Equal(-7.60m, profit.Profit);
        Assert.Equal("Loses money", profit.Note);
    }

    [Fact]
    public void A_missing_cost_leaves_the_profit_empty()
    {
        var profit = ProfitRules.Work(Mug with { UnitCost = null }, MugFees, LastMonday, LastWeek(MugOrders()));

        Assert.Equal("Cost missing", profit.Note);
        Assert.Equal(1049.58m, profit.Sales);
        Assert.Null(profit.CostTotal);
        Assert.Null(profit.Profit);
        Assert.Null(profit.Margin);
    }

    [Fact]
    public void A_week_with_no_sales_gives_0()
    {
        var profit = ProfitRules.Work(Mug, MugFees, LastMonday, week: null);

        Assert.Equal(0, profit.Units);
        Assert.Equal(0m, profit.Profit);
        Assert.Null(profit.Margin);
    }

    /// <summary>6 mugs a day for 28 days, with $20.00 of discounts in the last week.</summary>
    private static List<OrderLine> MugOrders() =>
        Enumerable.Range(0, 28)
            .Select(i => Order(Mug.Sku, Settings.SalesFrom.AddDays(i), quantity: 6, price: 6 * 24.99m,
                discount: i >= 24 ? 5.00m : 0))
            .ToList();

    private static WeekSales LastWeek(List<OrderLine> orders) =>
        SalesTotals.Weekly(orders, Settings).Single(w => w.WeekStart == LastMonday);

    private static OrderLine Order(
        string sku, DateOnly day, int quantity, decimal price, decimal discount = 0, string status = "Shipped") =>
        new("SAMPLE-ORDER", Guid.NewGuid().ToString(), day.ToDateTime(new TimeOnly(23, 30)), status,
            sku, quantity, "USD", price, discount);
}
