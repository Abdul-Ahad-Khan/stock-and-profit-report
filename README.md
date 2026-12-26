# Seller stock and profit report

Turns three seller reports into one Excel file that shows what to reorder and what each product earned.

![The action list: 12 products with a status, an order-by date and a quantity, most urgent first](docs/action-list.png)

**[Download the finished Excel file](docs/seller-report-sample.xlsx)**

> Sample project on made-up data. Not connected to, endorsed by or affiliated with Amazon.

It answers three questions for someone who copies sales numbers into spreadsheets every week:

1. Which products will run out, and when?
2. When should I reorder, and how many?
3. What did each product earn last week, after fees and costs?

## How the numbers work

Take the mug, `SAMPLE-MUG-01`, on January 10, 2027. It sold 168 units in 28 days. There are 150 ready to sell and 50 on the way. The supplier needs 30 days, the seller keeps 7 safety days, a new order should last 30 days, and a carton holds 24.

| Step | Sum | Result |
|---|---|---|
| Sales per day | 168 ÷ 28 | 6 |
| Reorder level | 6 × (30 + 7) | 222 |
| Order-by date | (200 − 222) ÷ 6 = −3.7, down to −4 days | January 6 |
| Quantity | 6 × (30 + 7 + 30) − 200 = 202, up to 9 cartons | 216 |

There are 200 in total, which is below 222, so the status is **Order now**.

Its profit for January 4 to 10:

| Line | Sum | Amount |
|---|---|---|
| Sales | 42 × 24.99 | $1,049.58 |
| Discounts | | −$20.00 |
| Fees | 42 × (3.75 + 4.50) | −$346.50 |
| Product cost | 42 × 6.40 | −$268.80 |
| **Profit** | | **$414.28** |

Every rule is also written in plain words on the third sheet of the Excel file. The safety days, days to cover and other choices are in [settings.json](settings.json).

## How to run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and SQL Server on Windows. LocalDB, which comes with Visual Studio's data tools, is enough.

```
git clone https://github.com/Abdul-Ahad-Khan/stock-and-profit-report
cd stock-and-profit-report
dotnet run --project src/SellerReport
```

The last command creates the database, loads the four files and writes `output/seller-report.xlsx`.

For another SQL Server, change `connectionString` in `settings.json`, or put it in the `SELLER_REPORT_DB` environment variable, which keeps a password out of the files.

## How it's built

| Part | What it does |
|---|---|
| [sample-data](sample-data) | Four made-up input files: orders, stock, fees and the seller's own costs. The first three use the column names of Amazon's reports |
| [sql](sql) | The tables and the two sales queries |
| [Data](src/SellerReport/Data) | Reads the files and saves each one in a single transaction. A row that is already there is updated, so loading a file twice doesn't double the sales |
| [Rules](src/SellerReport/Rules) | The reorder, status and profit rules in C#, with no database or Excel in them |
| [Output](src/SellerReport/Output) | Writes the Excel file |
| [tests](tests/SellerReport.Tests) | Nine tests, starting with the mug above |

Built with C#, SQL Server, Dapper, CsvHelper, ClosedXML and xUnit.

## How it's checked

```
dotnet test
dotnet run --project src/SellerReport -- check
```

The first runs the nine tests, without a database. The second loads everything twice, sees that the row counts stay the same, and compares the SQL totals with a separate sum over the files. Both run on Windows with LocalDB after each change to the code.

## What it leaves out

Advertising, storage fees, returns, shipping to Amazon, tax, other countries and a live connection to a seller account. Real profit will be lower than shown.

A version for a real seller would start with one of their own reports, to confirm what each column means and which time zone the dates use. After that it could add the missing costs, several sellers in one run, or a scheduled run every Monday.
