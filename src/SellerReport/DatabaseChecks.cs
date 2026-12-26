using SellerReport.Rules;

namespace SellerReport;

/// <summary>The checks that need a real database: loading twice, and SQL against plain C#.</summary>
public static class DatabaseChecks
{
    public static bool Run(string input, Settings settings, Database database)
    {
        database.Create();
        var loader = new Loader(database, settings);

        Console.WriteLine("First load");
        loader.LoadAll(input);
        var first = database.RowCounts();
        Console.WriteLine("Second load");
        loader.LoadAll(input);
        var second = database.RowCounts();

        var orders = InputFiles.ReadOrders(input);
        var products = InputFiles.ReadStock(input).Count;
        var expectedRows = new Dictionary<string, int>
        {
            ["Product"] = products,
            ["OrderLine"] = orders.Count,
            ["StockSnapshot"] = products,
            ["FeeEstimate"] = InputFiles.ReadFees(input).Count
        };

        Console.WriteLine();
        var passed = true;
        foreach (var table in Database.DataTables)
            passed &= Say(
                first[table] == second[table] && first[table] == expectedRows[table],
                $"{table}: {expectedRows[table]:N0} in the file, {first[table]:N0} after one load, {second[table]:N0} after two");

        var recent = database.UnitsLast28Days();
        passed &= Say(
            recent.Count == products && recent.All(r => r == SalesTotals.Recent(r.Sku, orders, settings)),
            $"Units in the last {settings.SalesDays} days: SQL and C# agree for {recent.Count} products");

        var weekly = database.WeeklySales();
        var expectedWeeks = SalesTotals.Weekly(orders, settings);
        passed &= Say(
            weekly.ToHashSet().SetEquals(expectedWeeks) && weekly.Count == expectedWeeks.Count,
            $"Weekly sales: SQL and C# agree on {weekly.Count} rows, {weekly.Sum(w => w.Sales):N2} dollars in total");

        Console.WriteLine(passed ? "All checks passed." : "Something doesn't match. See the lines marked NO.");
        return passed;
    }

    private static bool Say(bool passed, string text)
    {
        Console.WriteLine($"{(passed ? "ok" : "NO"),-4}{text}");
        return passed;
    }
}
