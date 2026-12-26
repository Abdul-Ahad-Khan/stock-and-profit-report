-- Units sold per product in the last 28 days, and the first day each product ever sold.
--
-- It starts from Product and uses a LEFT JOIN, so a product with no sales still gets a row.
-- The cancelled filter sits in the join. In a WHERE it would remove the products with no sales.
--
-- @SalesFrom is the first of the 28 days. @DayAfterReport is the day after the report date,
-- because "before the next day" also catches an order placed at 11 pm.

SELECT
    p.Sku,
    SUM(CASE WHEN o.PurchaseDate >= @SalesFrom THEN o.Quantity ELSE 0 END) AS Units,
    MIN(o.PurchaseDate) AS FirstSale
FROM dbo.Product AS p
LEFT JOIN dbo.OrderLine AS o
    ON  o.SellerCode = p.SellerCode
    AND o.Sku = p.Sku
    AND o.OrderStatus <> 'Cancelled'
    AND o.PurchaseDate < @DayAfterReport
WHERE p.SellerCode = @SellerCode
GROUP BY p.Sku
ORDER BY p.Sku;
