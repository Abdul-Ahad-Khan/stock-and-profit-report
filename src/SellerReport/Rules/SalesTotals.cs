namespace SellerReport.Rules;

/// <summary>
/// The same two sums as the SQL queries, done in plain C# over a list of order lines.
/// The report uses the SQL. This is the second opinion: the tests use it without a database,
/// and the "check" command compares it with what SQL returned.
/// </summary>
public static class SalesTotals
{
    public static bool Counts(OrderLine line) =>
        !string.Equals(line.Status, "Cancelled", StringComparison.OrdinalIgnoreCase);

    public static RecentSales Recent(string sku, IEnumerable<OrderLine> lines, Settings settings)
    {
        var sold = lines
            .Where(l => l.Sku == sku && Counts(l) && Day(l) <= settings.ReportDate)
            .ToList();
        return new RecentSales(
            sku,
            sold.Where(l => Day(l) >= settings.SalesFrom).Sum(l => l.Quantity),
            sold.Count == 0 ? null : sold.Min(Day));
    }

    public static List<WeekSales> Weekly(IEnumerable<OrderLine> lines, Settings settings) =>
        lines
            .Where(l => Counts(l) && Day(l) >= settings.FirstDay && Day(l) <= settings.ReportDate)
            .GroupBy(l => (l.Sku, Week: ProfitRules.WeekStart(Day(l))))
            .Select(g => new WeekSales(
                g.Key.Sku, g.Key.Week, g.Sum(l => l.Quantity), g.Sum(l => l.ItemPrice), g.Sum(l => l.Discount)))
            .OrderBy(w => w.WeekStart).ThenBy(w => w.Sku, StringComparer.Ordinal)
            .ToList();

    private static DateOnly Day(OrderLine line) => DateOnly.FromDateTime(line.PurchaseDate);
}
