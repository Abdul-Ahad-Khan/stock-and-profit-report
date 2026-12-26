-- Units, sales and discounts per product and week. Weeks run Monday to Sunday.
--
-- January 1, 1900 was a Monday, so the days since then, modulo 7, say how far a date is
-- into its week. Taking them away gives that week's Monday, whatever the server's language.

SELECT
    o.Sku,
    w.WeekStart,
    SUM(o.Quantity)  AS Units,
    SUM(o.ItemPrice) AS Sales,
    SUM(o.Discount)  AS Discounts
FROM dbo.OrderLine AS o
CROSS APPLY
(
    SELECT DATEADD(DAY, -(DATEDIFF(DAY, '19000101', o.PurchaseDate) % 7), CAST(o.PurchaseDate AS date)) AS WeekStart
) AS w
WHERE o.SellerCode = @SellerCode
  AND o.OrderStatus <> 'Cancelled'
  AND o.PurchaseDate >= @FirstDay
  AND o.PurchaseDate < @DayAfterReport
GROUP BY o.Sku, w.WeekStart
ORDER BY w.WeekStart, o.Sku;
