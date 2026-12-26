using System.Data;
using Dapper;

namespace SellerReport;

/// <summary>
/// Saves the four files. Each file is one transaction, so a file is either fully in or not in at all.
/// Every row is found by its key first: if it is there it is updated, and if not it is added.
/// That is why loading the same file twice doesn't double the sales.
/// </summary>
public class Loader(Database database, Settings settings)
{
    public void LoadAll(string folder)
    {
        // Read everything before saving anything, so a bad file is found early.
        var stock = InputFiles.ReadStock(folder);
        var costs = InputFiles.ReadCosts(folder);
        var fees = InputFiles.ReadFees(folder);
        var orders = InputFiles.ReadOrders(folder);

        var known = stock.Select(s => s.Sku).ToHashSet(StringComparer.OrdinalIgnoreCase);
        CheckKnown(InputFiles.Costs, costs.Select(c => c.Sku), known);
        CheckKnown(InputFiles.Fees, fees.Select(f => f.Sku), known);
        CheckKnown(InputFiles.Orders, orders.Select(o => o.Sku), known);
        CheckDollars(InputFiles.Fees, fees.Select(f => f.Currency));
        CheckDollars(InputFiles.Orders, orders.Select(o => o.Currency));

        Save(InputFiles.Stock, stock.Count, SaveStock(stock));
        Save(InputFiles.Costs, costs.Count, SaveCosts(costs));
        Save(InputFiles.Fees, fees.Count, SaveFees(fees));
        Save(InputFiles.Orders, orders.Count, SaveOrders(orders));
    }

    private Action<IDbConnection, IDbTransaction> SaveStock(List<StockLine> lines) => (connection, transaction) =>
    {
        connection.Execute(
            """
            UPDATE dbo.Product SET Asin = @Asin, ProductName = @Name
            WHERE SellerCode = @SellerCode AND Sku = @Sku;

            IF @@ROWCOUNT = 0
                INSERT dbo.Product (SellerCode, Sku, Asin, ProductName) VALUES (@SellerCode, @Sku, @Asin, @Name);

            UPDATE dbo.StockSnapshot
            SET ReadyToSell = @ReadyToSell, InboundShipped = @Shipped, InboundReceiving = @Receiving
            WHERE SellerCode = @SellerCode AND Sku = @Sku AND ReportDate = @ReportDate;

            IF @@ROWCOUNT = 0
                INSERT dbo.StockSnapshot (SellerCode, Sku, ReportDate, ReadyToSell, InboundShipped, InboundReceiving)
                VALUES (@SellerCode, @Sku, @ReportDate, @ReadyToSell, @Shipped, @Receiving);
            """,
            lines.Select(l => new
            {
                settings.SellerCode, ReportDate, l.Sku, l.Asin, l.Name, l.ReadyToSell, l.Shipped, l.Receiving
            }), transaction);
    };

    private Action<IDbConnection, IDbTransaction> SaveCosts(List<CostLine> lines) => (connection, transaction) =>
        connection.Execute(
            """
            UPDATE dbo.Product SET UnitCost = @UnitCost, SupplierDays = @SupplierDays, CartonSize = @CartonSize
            WHERE SellerCode = @SellerCode AND Sku = @Sku;
            """,
            lines.Select(l => new { settings.SellerCode, l.Sku, l.UnitCost, l.SupplierDays, l.CartonSize }),
            transaction);

    private Action<IDbConnection, IDbTransaction> SaveFees(List<FeeLine> lines) => (connection, transaction) =>
        connection.Execute(
            """
            UPDATE dbo.FeeEstimate SET Currency = @Currency, ReferralFee = @Referral, FulfilmentFee = @Fulfilment
            WHERE SellerCode = @SellerCode AND Sku = @Sku AND ReportDate = @ReportDate;

            IF @@ROWCOUNT = 0
                INSERT dbo.FeeEstimate (SellerCode, Sku, ReportDate, Currency, ReferralFee, FulfilmentFee)
                VALUES (@SellerCode, @Sku, @ReportDate, @Currency, @Referral, @Fulfilment);
            """,
            lines.Select(l => new { settings.SellerCode, ReportDate, l.Sku, l.Currency, l.Referral, l.Fulfilment }),
            transaction);

    // An order can change after it was first loaded, for example when the buyer cancels. So a row
    // that is already there is updated, not skipped.
    private Action<IDbConnection, IDbTransaction> SaveOrders(List<OrderLine> lines) => (connection, transaction) =>
        connection.Execute(
            """
            UPDATE dbo.OrderLine
            SET PurchaseDate = @PurchaseDate, OrderStatus = @Status, Sku = @Sku, Quantity = @Quantity,
                Currency = @Currency, ItemPrice = @ItemPrice, Discount = @Discount
            WHERE SellerCode = @SellerCode AND AmazonOrderId = @OrderId AND OrderItemId = @OrderItemId;

            IF @@ROWCOUNT = 0
                INSERT dbo.OrderLine (SellerCode, AmazonOrderId, OrderItemId, PurchaseDate, OrderStatus,
                                      Sku, Quantity, Currency, ItemPrice, Discount)
                VALUES (@SellerCode, @OrderId, @OrderItemId, @PurchaseDate, @Status,
                        @Sku, @Quantity, @Currency, @ItemPrice, @Discount);
            """,
            lines.Select(l => new
            {
                settings.SellerCode, l.OrderId, l.OrderItemId, l.PurchaseDate, l.Status,
                l.Sku, l.Quantity, l.Currency, l.ItemPrice, l.Discount
            }), transaction);

    private DateTime ReportDate => settings.ReportDate.ToDateTime(TimeOnly.MinValue);

    private void Save(string fileName, int rows, Action<IDbConnection, IDbTransaction> save)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        save(connection, transaction);
        connection.Execute(
            "INSERT dbo.LoadRun (SellerCode, FileName, RowsInFile) VALUES (@SellerCode, @fileName, @rows);",
            new { settings.SellerCode, fileName, rows }, transaction);
        transaction.Commit();
        Console.WriteLine($"  {fileName,-12} {rows,6:N0} rows");
    }

    private static void CheckKnown(string file, IEnumerable<string> skus, HashSet<string> known)
    {
        var missing = skus.Where(s => !known.Contains(s)).Distinct().ToList();
        if (missing.Count > 0)
            throw new InvalidDataException(
                $"{file} has products that are not in {InputFiles.Stock}: {string.Join(", ", missing.Take(5))}.");
    }

    private static void CheckDollars(string file, IEnumerable<string> currencies)
    {
        if (currencies.FirstOrDefault(c => c != "USD") is { } other)
            throw new InvalidDataException($"{file} has amounts in {other}. This version only handles US dollars.");
    }
}
