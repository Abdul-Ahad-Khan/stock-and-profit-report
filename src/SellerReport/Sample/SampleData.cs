using System.Globalization;
using System.Text;

namespace SellerReport.Sample;

/// <summary>
/// Writes the four made-up input files. The seed is fixed, so every run gives the same files.
/// Nothing here comes from a real seller, order or product.
/// </summary>
public static class SampleData
{
    private const int Seed = 20270110;

    /// <summary>
    /// WeeklyUnits is what a product sells in a normal week. UnitCost is empty for the product
    /// whose seller "forgot" to give a cost.
    /// </summary>
    private record Item(
        string Sku, string Name, decimal Price, decimal ReferralFee, decimal FulfilmentFee, decimal? UnitCost,
        int SupplierDays, int CartonSize, int ReadyToSell, int Shipped, int Receiving, int WeeklyUnits)
    {
        public DateOnly? OnSaleFrom { get; init; }

        /// <summary>The mug sells exactly 42 a week, so the worked example can be checked on paper.</summary>
        public bool ExactWeeks { get; init; }
    }

    private static readonly Item[] Items =
    [
        // The worked example: should have been ordered four days ago.
        new("SAMPLE-MUG-01", "Stoneware mug, 350 ml", 24.99m, 3.75m, 4.50m, 6.40m, 30, 24, 150, 30, 20, 42) { ExactWeeks = true },
        // Sells out within days.
        new("SAMPLE-BOTTLE-01", "Steel water bottle, 750 ml", 21.99m, 3.30m, 4.75m, 5.20m, 25, 20, 38, 0, 0, 84),
        // About a year of stock.
        new("SAMPLE-CANDLE-01", "Soy candle, cedar", 16.99m, 2.55m, 4.10m, 3.90m, 21, 36, 730, 0, 0, 14),
        // No sales at all.
        new("SAMPLE-FRAME-01", "Oak photo frame, A4", 27.99m, 4.20m, 5.30m, 8.75m, 30, 12, 85, 0, 0, 0),
        // On sale for only 10 days.
        new("SAMPLE-LAMP-01", "Clip-on reading lamp", 19.99m, 3.00m, 4.40m, 6.10m, 28, 20, 120, 0, 0, 21) { OnSaleFrom = new(2027, 1, 1) },
        // Loses money on every unit.
        new("SAMPLE-UMBRELLA-01", "Folding umbrella", 14.99m, 2.25m, 5.40m, 8.10m, 30, 24, 260, 0, 0, 28),
        // Cost missing.
        new("SAMPLE-APRON-01", "Cotton apron, grey", 22.99m, 3.45m, 4.30m, null, 28, 20, 170, 0, 0, 21),
        // Five ordinary products.
        new("SAMPLE-TOWEL-01", "Kitchen towels, set of 4", 18.99m, 2.85m, 4.60m, 4.80m, 20, 24, 180, 0, 0, 35),
        new("SAMPLE-BOARD-01", "Bamboo cutting board", 29.99m, 4.50m, 6.20m, 7.90m, 45, 10, 240, 60, 0, 21),
        new("SAMPLE-JAR-01", "Glass storage jars, set of 3", 25.99m, 3.90m, 6.75m, 7.20m, 21, 12, 200, 60, 0, 28),
        new("SAMPLE-NOTEBOOK-01", "Dotted notebook, A5", 12.99m, 1.95m, 3.60m, 2.40m, 14, 40, 230, 0, 0, 49),
        new("SAMPLE-BASKET-01", "Woven storage basket", 32.99m, 4.95m, 7.10m, 9.80m, 35, 8, 150, 0, 0, 14)
    ];

    public static void Write(string folder, Settings settings)
    {
        Directory.CreateDirectory(folder);
        var random = new Random(Seed);
        var lines = Items.SelectMany(item => LinesFor(item, settings, random))
            .OrderBy(l => l.At).ThenBy(l => l.Item.Sku, StringComparer.Ordinal)
            .ToList();

        WriteOrders(Path.Combine(folder, InputFiles.Orders), lines, random);
        WriteStock(Path.Combine(folder, InputFiles.Stock));
        WriteFees(Path.Combine(folder, InputFiles.Fees));
        WriteCosts(Path.Combine(folder, InputFiles.Costs));
    }

    private record Line(Item Item, DateTime At, string Status, int Quantity, decimal Price, decimal Discount);

    private static IEnumerable<Line> LinesFor(Item item, Settings settings, Random random)
    {
        if (item.WeeklyUnits == 0)
            yield break;

        var start = item.OnSaleFrom ?? settings.FirstDay;

        for (var monday = Rules.ProfitRules.WeekStart(start); monday <= settings.ReportDate; monday = monday.AddDays(7))
        {
            var days = Enumerable.Range(0, 7).Select(monday.AddDays)
                .Where(d => d >= start && d <= settings.ReportDate)
                .ToArray();

            // A normal week goes up or down by as much as a quarter. A part week sells its share.
            var units = item.WeeklyUnits * days.Length / 7;
            if (!item.ExactWeeks)
                units = Math.Max(1, (int)Math.Round(units * (0.75 + random.NextDouble() / 2)));

            // The mug has exactly $20.00 of discounts a week: four lines with $5.00 off.
            var mugDiscountsLeft = item.ExactWeeks ? 4 : 0;

            while (units > 0)
            {
                var quantity = Math.Min(units, random.Next(100) switch { < 74 => 1, < 93 => 2, _ => 3 });
                units -= quantity;
                var price = item.Price * quantity;
                decimal discount = 0;
                if (mugDiscountsLeft > 0)
                {
                    discount = 5.00m;
                    mugDiscountsLeft--;
                }
                else if (!item.ExactWeeks && random.Next(100) < 6)
                {
                    discount = Math.Round(price * 0.10m, 2);
                }

                yield return new Line(item, RandomTime(days, random), "Shipped", quantity, price, discount);

                // Now and then a buyer cancels. These lines must never count as sales.
                if (random.Next(100) < 3)
                    yield return new Line(item, RandomTime(days, random), "Cancelled", 1, item.Price, 0);
            }
        }
    }

    private static DateTime RandomTime(DateOnly[] days, Random random) =>
        days[random.Next(days.Length)].ToDateTime(new TimeOnly(random.Next(24), random.Next(60), random.Next(60)));

    private static void WriteOrders(string path, List<Line> lines, Random random)
    {
        var order = 0;
        var rows = lines.Select((line, index) =>
        {
            // About 1 line in 20 joins the order before it, so some orders hold two products.
            var joins = index > 0
                && lines[index - 1].At.Date == line.At.Date
                && lines[index - 1].Status == line.Status
                && lines[index - 1].Item != line.Item
                && random.Next(100) < 5;
            if (!joins)
                order++;
            var at = joins ? lines[index - 1].At : line.At;

            return new[]
            {
                $"SAMPLE-{order:0000000}",
                $"SAMPLE-ITEM-{index + 1:0000000}",
                at.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "+00:00",
                line.Status, line.Item.Sku, Text(line.Quantity), "USD", Text(line.Price), Text(line.Discount)
            };
        });

        WriteFile(path, '\t',
        [
            "amazon-order-id", "order-item-id", "purchase-date", "order-status", "sku",
            "quantity", "currency", "item-price", "item-promotion-discount"
        ], rows);
    }

    private static void WriteStock(string path) => WriteFile(path, '\t',
        [
            "sku", "asin", "product-name", "afn-fulfillable-quantity",
            "afn-inbound-shipped-quantity", "afn-inbound-receiving-quantity"
        ],
        Items.Select((i, n) => new[]
        {
            i.Sku, $"SAMPLE{n + 1:0000}", i.Name, Text(i.ReadyToSell), Text(i.Shipped), Text(i.Receiving)
        }));

    private static void WriteFees(string path) => WriteFile(path, '\t',
        ["sku", "currency", "estimated-referral-fee-per-unit", "expected-fulfillment-fee-per-unit"],
        Items.Select(i => new[] { i.Sku, "USD", Text(i.ReferralFee), Text(i.FulfilmentFee) }));

    private static void WriteCosts(string path) => WriteFile(path, ',',
        ["sku", "unit-cost", "supplier-days", "carton-size"],
        Items.Select(i => new[]
        {
            i.Sku, i.UnitCost is { } cost ? Text(cost) : "", Text(i.SupplierDays), Text(i.CartonSize)
        }));

    private static void WriteFile(string path, char separator, string[] header, IEnumerable<string[]> rows)
    {
        // \n on every system, so the files are the same on Windows and Linux.
        var text = new StringBuilder();
        foreach (var row in rows.Prepend(header))
            text.Append(string.Join(separator, row)).Append('\n');
        File.WriteAllText(path, text.ToString());
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Text(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
