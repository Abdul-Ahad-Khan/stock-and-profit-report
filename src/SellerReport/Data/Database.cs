using Dapper;
using Microsoft.Data.SqlClient;

namespace SellerReport;

/// <summary>Everything that talks to SQL Server. The two report queries are in the sql folder.</summary>
public class Database(Settings settings, string sqlFolder)
{
    public static readonly string[] DataTables = ["Product", "OrderLine", "StockSnapshot", "FeeEstimate"];

    private DateTime ReportDate => settings.ReportDate.ToDateTime(TimeOnly.MinValue);

    public SqlConnection Open()
    {
        var connection = new SqlConnection(settings.ConnectionString);
        connection.Open();
        return connection;
    }

    /// <summary>Makes the database and its tables if they are missing. It never drops anything.</summary>
    public void Create()
    {
        var target = new SqlConnectionStringBuilder(settings.ConnectionString);
        var name = target.InitialCatalog;
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("The connection string needs a Database name.");
        target.InitialCatalog = "master";

        using (var master = new SqlConnection(target.ConnectionString))
        {
            master.Open();
            // QUOTENAME keeps an odd database name from being read as a command.
            master.Execute(
                """
                IF DB_ID(@name) IS NULL
                BEGIN
                    DECLARE @command nvarchar(300) = N'CREATE DATABASE ' + QUOTENAME(@name);
                    EXEC (@command);
                END
                """, new { name });
        }

        using var connection = Open();
        connection.Execute(Script("1-create-tables.sql"));
    }

    public List<RecentSales> UnitsLast28Days(string? script = null)
    {
        using var connection = Open();
        return connection.Query<(string Sku, int Units, DateTime? FirstSale)>(
                script ?? Script("2-units-last-28-days.sql"),
                new
                {
                    settings.SellerCode,
                    SalesFrom = settings.SalesFrom.ToDateTime(TimeOnly.MinValue),
                    DayAfterReport = ReportDate.AddDays(1)
                })
            .Select(r => new RecentSales(
                r.Sku, r.Units, r.FirstSale is { } first ? DateOnly.FromDateTime(first) : null))
            .ToList();
    }

    public List<WeekSales> WeeklySales(string? script = null)
    {
        using var connection = Open();
        return connection.Query<(string Sku, DateTime WeekStart, int Units, decimal Sales, decimal Discounts)>(
                script ?? Script("3-weekly-sales.sql"),
                new
                {
                    settings.SellerCode,
                    FirstDay = settings.FirstDay.ToDateTime(TimeOnly.MinValue),
                    DayAfterReport = ReportDate.AddDays(1)
                })
            .Select(r => new WeekSales(r.Sku, DateOnly.FromDateTime(r.WeekStart), r.Units, r.Sales, r.Discounts))
            .ToList();
    }

    public List<Product> Products()
    {
        using var connection = Open();
        var rows = connection.Query<(string Sku, string Name, decimal? UnitCost, int? SupplierDays, int? CartonSize)>(
            """
            SELECT Sku, ProductName, UnitCost, SupplierDays, CartonSize
            FROM dbo.Product
            WHERE SellerCode = @SellerCode
            ORDER BY Sku;
            """, new { settings.SellerCode });
        return rows.Select(r => r is { SupplierDays: { } supplierDays, CartonSize: { } cartonSize }
                ? new Product(r.Sku, r.Name, r.UnitCost, supplierDays, cartonSize)
                : throw new InvalidDataException($"{r.Sku} has no row in {InputFiles.Costs}. Add its supplier days and carton size."))
            .ToList();
    }

    public Dictionary<string, Stock> StockOnReportDate()
    {
        using var connection = Open();
        return connection.Query<(string Sku, int ReadyToSell, int OnItsWay)>(
                """
                SELECT Sku, ReadyToSell, InboundShipped + InboundReceiving
                FROM dbo.StockSnapshot
                WHERE SellerCode = @SellerCode AND ReportDate = @ReportDate;
                """, new { settings.SellerCode, ReportDate })
            .ToDictionary(r => r.Sku, r => new Stock(r.ReadyToSell, r.OnItsWay));
    }

    public Dictionary<string, Fees> FeesOnReportDate()
    {
        using var connection = Open();
        return connection.Query<(string Sku, decimal Referral, decimal Fulfilment)>(
                """
                SELECT Sku, ReferralFee, FulfilmentFee
                FROM dbo.FeeEstimate
                WHERE SellerCode = @SellerCode AND ReportDate = @ReportDate;
                """, new { settings.SellerCode, ReportDate })
            .ToDictionary(r => r.Sku, r => new Fees(r.Referral, r.Fulfilment));
    }

    public Dictionary<string, int> RowCounts()
    {
        using var connection = Open();
        return DataTables.ToDictionary(
            table => table,
            table => connection.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM dbo.{table} WHERE SellerCode = @SellerCode;", new { settings.SellerCode }));
    }

    public string Script(string name) => File.ReadAllText(Path.Combine(sqlFolder, name));
}
