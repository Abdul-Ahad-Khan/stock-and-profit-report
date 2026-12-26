-- Creates the five tables if they are not there yet. Running it again changes nothing.
-- SellerCode is in every key, so more sellers can be added later without changing the tables.

IF OBJECT_ID(N'dbo.Product') IS NULL
CREATE TABLE dbo.Product
(
    SellerCode    varchar(30)    NOT NULL,
    Sku           varchar(40)    NOT NULL,
    Asin          varchar(20)    NOT NULL,
    ProductName   nvarchar(200)  NOT NULL,
    UnitCost      decimal(10, 2) NULL,      -- empty until the seller gives a cost
    SupplierDays  int            NULL,
    CartonSize    int            NULL,
    CONSTRAINT PK_Product PRIMARY KEY (SellerCode, Sku)
);

IF OBJECT_ID(N'dbo.OrderLine') IS NULL
CREATE TABLE dbo.OrderLine
(
    SellerCode     varchar(30)    NOT NULL,
    AmazonOrderId  varchar(30)    NOT NULL,
    OrderItemId    varchar(30)    NOT NULL,
    PurchaseDate   datetime2(0)   NOT NULL,
    OrderStatus    varchar(30)    NOT NULL,
    Sku            varchar(40)    NOT NULL,
    Quantity       int            NOT NULL,
    Currency       char(3)        NOT NULL,
    ItemPrice      decimal(10, 2) NOT NULL,  -- for the whole line, not for one unit
    Discount       decimal(10, 2) NOT NULL,
    CONSTRAINT PK_OrderLine PRIMARY KEY (SellerCode, AmazonOrderId, OrderItemId),
    CONSTRAINT FK_OrderLine_Product FOREIGN KEY (SellerCode, Sku) REFERENCES dbo.Product (SellerCode, Sku)
);

IF OBJECT_ID(N'dbo.StockSnapshot') IS NULL
CREATE TABLE dbo.StockSnapshot
(
    SellerCode        varchar(30) NOT NULL,
    Sku               varchar(40) NOT NULL,
    ReportDate        date        NOT NULL,
    ReadyToSell       int         NOT NULL,
    InboundShipped    int         NOT NULL,
    InboundReceiving  int         NOT NULL,
    CONSTRAINT PK_StockSnapshot PRIMARY KEY (SellerCode, Sku, ReportDate),
    CONSTRAINT FK_StockSnapshot_Product FOREIGN KEY (SellerCode, Sku) REFERENCES dbo.Product (SellerCode, Sku)
);

IF OBJECT_ID(N'dbo.FeeEstimate') IS NULL
CREATE TABLE dbo.FeeEstimate
(
    SellerCode     varchar(30)    NOT NULL,
    Sku            varchar(40)    NOT NULL,
    ReportDate     date           NOT NULL,
    Currency       char(3)        NOT NULL,
    ReferralFee    decimal(10, 2) NOT NULL,  -- for one unit
    FulfilmentFee  decimal(10, 2) NOT NULL,  -- for one unit
    CONSTRAINT PK_FeeEstimate PRIMARY KEY (SellerCode, Sku, ReportDate),
    CONSTRAINT FK_FeeEstimate_Product FOREIGN KEY (SellerCode, Sku) REFERENCES dbo.Product (SellerCode, Sku)
);

-- A diary of loads: every file loaded adds one row here, even when its data was already in.
IF OBJECT_ID(N'dbo.LoadRun') IS NULL
CREATE TABLE dbo.LoadRun
(
    LoadRunId   int IDENTITY(1, 1) NOT NULL,
    SellerCode  varchar(30)        NOT NULL,
    FileName    nvarchar(260)      NOT NULL,
    LoadedAt    datetime2(0)       NOT NULL CONSTRAINT DF_LoadRun_LoadedAt DEFAULT SYSUTCDATETIME(),
    RowsInFile  int                NOT NULL,
    CONSTRAINT PK_LoadRun PRIMARY KEY (LoadRunId)
);
