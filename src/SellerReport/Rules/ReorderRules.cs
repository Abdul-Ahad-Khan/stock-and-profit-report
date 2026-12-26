namespace SellerReport.Rules;

/// <summary>
/// The three reorder sums. Sales per day is units ÷ days, but it is never rounded on its own:
/// each method multiplies first and divides last. That way 4 units in 28 days over 35 days
/// is exactly 5, and not 4.9999, which would change a status or add a carton.
/// </summary>
public static class ReorderRules
{
    /// <summary>Order when total stock falls to this level: sales per day × (supplier days + safety days).</summary>
    public static decimal ReorderLevel(int units, int days, int supplierDays, int safetyDays) =>
        (decimal)units * (supplierDays + safetyDays) / days;

    /// <summary>Report date + (total stock − reorder level) ÷ sales per day, rounded down.</summary>
    public static DateOnly OrderByDate(
        DateOnly reportDate, int totalStock, int units, int days, int supplierDays, int safetyDays)
    {
        var stockAboveLevel = (decimal)totalStock * days - (decimal)units * (supplierDays + safetyDays);
        return reportDate.AddDays((int)Math.Floor(stockAboveLevel / units));
    }

    /// <summary>
    /// Sales per day × (supplier days + safety days + days to cover) − total stock,
    /// rounded up to full cartons. Never below 0.
    /// </summary>
    public static int Quantity(
        int totalStock, int units, int days, int supplierDays, int safetyDays, int daysToCover, int cartonSize)
    {
        var unitsShortTimesDays =
            (decimal)units * (supplierDays + safetyDays + daysToCover) - (decimal)totalStock * days;
        var cartons = (int)Math.Ceiling(unitsShortTimesDays / ((decimal)days * cartonSize));
        return Math.Max(0, cartons) * cartonSize;
    }
}
