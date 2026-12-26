namespace SellerReport.Rules;

public record Report(List<ActionRow> Actions, List<ProfitRow> Profits);

/// <summary>Puts products, stock, fees and sales together. It knows nothing about SQL or Excel.</summary>
public static class ReportBuilder
{
    public static Report Build(
        List<Product> products, Dictionary<string, Stock> stock, Dictionary<string, Fees> fees,
        List<RecentSales> recent, List<WeekSales> weekly, Settings settings)
    {
        var recentBySku = recent.ToDictionary(r => r.Sku);
        var weeklyByKey = weekly.ToDictionary(w => (w.Sku, w.WeekStart));

        var actions = products
            .Where(p => stock.ContainsKey(p.Sku))
            .Select(p => ActionRules.Decide(
                p, stock[p.Sku], recentBySku.GetValueOrDefault(p.Sku) ?? new RecentSales(p.Sku, 0, null), settings))
            .OrderBy(a => a.Status)
            .ThenBy(a => a.OrderBy ?? DateOnly.MaxValue)
            .ThenBy(a => a.Product.Sku, StringComparer.Ordinal)
            .ToList();

        // Every product gets a row for every week, so a week without sales shows 0 and isn't just missing.
        var profits = (
            from week in WeeksNewestFirst(settings)
            from product in products
            select WithPartWeek(
                ProfitRules.Work(
                    product, fees.GetValueOrDefault(product.Sku), week, weeklyByKey.GetValueOrDefault((product.Sku, week))),
                settings)).ToList();

        return new Report(actions, profits);
    }

    private static IEnumerable<DateOnly> WeeksNewestFirst(Settings settings)
    {
        var oldest = ProfitRules.WeekStart(settings.FirstDay);
        for (var week = ProfitRules.WeekStart(settings.ReportDate); week >= oldest; week = week.AddDays(-7))
            yield return week;
    }

    /// <summary>The first or last week can be cut short by the dates of the report. Say so on the row.</summary>
    private static ProfitRow WithPartWeek(ProfitRow row, Settings settings)
    {
        var from = row.WeekStart < settings.FirstDay ? settings.FirstDay : row.WeekStart;
        var to = row.WeekEnd > settings.ReportDate ? settings.ReportDate : row.WeekEnd;
        var days = to.DayNumber - from.DayNumber + 1;
        if (days == 7)
            return row;
        var part = $"Part week, {days} of 7 days";
        return row with { Note = row.Note == "" ? part : $"{row.Note}. {part}" };
    }
}
