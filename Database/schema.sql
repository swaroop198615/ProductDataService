-- Optional: the app creates all of this automatically on startup.
-- Run this manually only if you want to set the database up yourself.

IF DB_ID('ProductDb') IS NULL
    CREATE DATABASE ProductDb;
GO

USE ProductDb;
GO

CREATE TABLE dbo.Products (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(100) NOT NULL,
    Category    NVARCHAR(50)  NOT NULL,
    Price       DECIMAL(18,2) NOT NULL CHECK (Price > 0),
    Stock       INT           NOT NULL CHECK (Stock >= 0),
    CreatedAt   DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.Orders (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    ProductId   INT NOT NULL REFERENCES dbo.Products(Id),
    Quantity    INT NOT NULL CHECK (Quantity > 0),
    OrderDate   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

INSERT INTO dbo.Products (Name, Category, Price, Stock) VALUES
    (N'Wireless Mouse',          N'Electronics', 799.00,  50),
    (N'Mechanical Keyboard',     N'Electronics', 3499.00, 25),
    (N'USB-C Hub',               N'Electronics', 1599.00, 40),
    (N'Notebook A5 (Pack of 5)', N'Stationery',  249.00,  120),
    (N'Gel Pen Set',             N'Stationery',  149.00,  200),
    (N'Desk Lamp',               N'Home',        1299.00, 30),
    (N'Water Bottle 1L',         N'Home',        399.00,  75);
GO
