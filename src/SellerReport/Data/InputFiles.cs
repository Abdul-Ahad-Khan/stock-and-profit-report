using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace SellerReport;

public record StockLine(string Sku, string Asin, string Name, int ReadyToSell, int Shipped, int Receiving);
public record FeeLine(string Sku, string Currency, decimal Referral, decimal Fulfilment);
public record CostLine(string Sku, decimal? UnitCost, int SupplierDays, int CartonSize);

/// <summary>
/// Reads the four input files. Only the named columns are read. A real order report also has the
/// buyer's city, state and postcode, and those are never touched.
/// </summary>
public static class InputFiles
{
    public const string Orders = "orders.txt";
    public const string Stock = "stock.txt";
    public const string Fees = "fees.txt";
    public const string Costs = "costs.csv";

    public static List<OrderLine> ReadOrders(string folder) => Read(folder, Orders, "\t", row =>
    {
        var status = Text(row, "order-status");
        var cancelled = status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase);

        // A cancelled line may have no price. Any other line without one must stop the load,
        // because guessing 0 would make the profit wrong without anyone noticing.
        return new OrderLine(
            Text(row, "amazon-order-id"),
            Text(row, "order-item-id"),
            DateTimeOffset.Parse(Text(row, "purchase-date"), CultureInfo.InvariantCulture).DateTime,
            status,
            Text(row, "sku"),
            Whole(row, "quantity"),
            cancelled ? Optional(row, "currency") ?? "USD" : Text(row, "currency"),
            cancelled ? OptionalMoney(row, "item-price") ?? 0 : Money(row, "item-price"),
            OptionalMoney(row, "item-promotion-discount") ?? 0);
    });

    public static List<StockLine> ReadStock(string folder) => Read(folder, Stock, "\t", row => new StockLine(
        Text(row, "sku"),
        Text(row, "asin"),
        Text(row, "product-name"),
        Whole(row, "afn-fulfillable-quantity"),
        Whole(row, "afn-inbound-shipped-quantity"),
        Whole(row, "afn-inbound-receiving-quantity")));

    public static List<FeeLine> ReadFees(string folder) => Read(folder, Fees, "\t", row => new FeeLine(
        Text(row, "sku"),
        Text(row, "currency"),
        Money(row, "estimated-referral-fee-per-unit"),
        Money(row, "expected-fulfillment-fee-per-unit")));

    public static List<CostLine> ReadCosts(string folder) => Read(folder, Costs, ",", row =>
    {
        var line = new CostLine(
            Text(row, "sku"), OptionalMoney(row, "unit-cost"), Whole(row, "supplier-days"), Whole(row, "carton-size"));
        if (line.CartonSize < 1)
            throw new FormatException("carton-size must be 1 or more.");
        return line;
    });

    private static List<T> Read<T>(string folder, string file, string separator, Func<CsvReader, T> readRow)
    {
        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = separator,
            // The tab files are plain text: a " in a product name is just a character.
            Mode = separator == "\t" ? CsvMode.NoEscape : CsvMode.RFC4180
        };
        using var csv = new CsvReader(new StreamReader(Path.Combine(folder, file)), configuration);
        var rows = new List<T>();
        csv.Read();
        csv.ReadHeader();
        while (csv.Read())
        {
            try
            {
                rows.Add(readRow(csv));
            }
            catch (Exception problem) when (problem is FormatException or CsvHelperException or OverflowException)
            {
                var reason = problem is CsvHelper.MissingFieldException ? "a column is missing." : problem.Message;
                throw new InvalidDataException($"{file}, line {csv.Parser.RawRow}: {reason}");
            }
        }
        return rows;
    }

    private static string Text(CsvReader row, string column) =>
        Optional(row, column) ?? throw new FormatException($"{column} is empty.");

    private static string? Optional(CsvReader row, string column)
    {
        var text = row.GetField(column)?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static int Whole(CsvReader row, string column) =>
        int.TryParse(Text(row, column), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"{column} is not a whole number.");

    private static decimal Money(CsvReader row, string column) =>
        OptionalMoney(row, column) ?? throw new FormatException($"{column} is empty.");

    private static decimal? OptionalMoney(CsvReader row, string column)
    {
        if (Optional(row, column) is not { } text)
            return null;
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new FormatException($"{column} is not an amount.");
    }
}
