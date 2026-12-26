using System.Text.Json;

namespace SellerReport;

/// <summary>The choices behind the report. They live in settings.json, so they can change without changing code.</summary>
public record Settings
{
    public string SellerCode { get; init; } = "SAMPLE-SELLER";
    public string InputFolder { get; init; } = "sample-data";
    public string OutputFile { get; init; } = "output/seller-report.xlsx";
    public DateOnly ReportDate { get; init; }

    /// <summary>How many days of orders the report covers, ending on the report date.</summary>
    public int DaysOfOrders { get; init; } = 90;

    /// <summary>Sales per day is worked out over this many days.</summary>
    public int SalesDays { get; init; } = 28;

    /// <summary>A product on sale for fewer days than this is "Too new" to judge.</summary>
    public int MinimumDaysOnSale { get; init; } = 14;

    /// <summary>Extra days of stock kept in case the supplier is late or sales go up.</summary>
    public int SafetyDays { get; init; } = 7;

    /// <summary>How many days of sales a new order should last once it arrives.</summary>
    public int DaysToCover { get; init; } = 30;

    public int OrderSoonDays { get; init; } = 14;
    public int TooMuchStockDays { get; init; } = 180;
    public string ConnectionString { get; init; } = "";

    public DateOnly FirstDay => ReportDate.AddDays(1 - DaysOfOrders);
    public DateOnly SalesFrom => ReportDate.AddDays(1 - SalesDays);

    public static Settings Load(string projectFolder)
    {
        var text = File.ReadAllText(Path.Combine(projectFolder, "settings.json"));
        var settings = JsonSerializer.Deserialize<Settings>(text, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("settings.json is empty.");

        // An environment variable wins, so a connection string with a password never has to be saved in a file.
        var fromEnvironment = Environment.GetEnvironmentVariable("SELLER_REPORT_DB");
        return string.IsNullOrWhiteSpace(fromEnvironment)
            ? settings
            : settings with { ConnectionString = fromEnvironment };
    }
}
