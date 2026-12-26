namespace SellerReport;

/// <summary>One line of one order. ItemPrice and Discount are for the whole line, not for one unit.</summary>
public record OrderLine(
    string OrderId, string OrderItemId, DateTime PurchaseDate, string Status,
    string Sku, int Quantity, string Currency, decimal ItemPrice, decimal Discount);

/// <summary>UnitCost is empty when the seller hasn't given a cost yet.</summary>
public record Product(string Sku, string Name, decimal? UnitCost, int SupplierDays, int CartonSize);

public record Stock(int ReadyToSell, int OnItsWay)
{
    public int Total => ReadyToSell + OnItsWay;
}

/// <summary>Estimated fees for one unit.</summary>
public record Fees(decimal Referral, decimal Fulfilment)
{
    public decimal PerUnit => Referral + Fulfilment;
}

/// <summary>Units sold in the last 28 days. FirstSale is empty when the product has never sold.</summary>
public record RecentSales(string Sku, int Units, DateOnly? FirstSale);

public record WeekSales(string Sku, DateOnly WeekStart, int Units, decimal Sales, decimal Discounts);
