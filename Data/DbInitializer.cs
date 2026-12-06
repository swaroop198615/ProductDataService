using Microsoft.Data.SqlClient;

namespace ProductDataService.Data;

/// <summary>
/// Creates the database, tables and a little sample data on first run so the
/// project works without running any scripts by hand. (The same SQL is also
/// in Database/schema.sql if you prefer to run it yourself.)
/// </summary>
public class DbInitializer
{
    private readonly string _connectionString;
    private readonly ILogger<DbInitializer> _logger;

    public DbInitializer(IConfiguration config, ILogger<DbInitializer> logger)
    {
        _connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        await CreateDatabaseIfMissingAsync();
        await CreateTablesAndSeedAsync();
    }

    private async Task CreateDatabaseIfMissingAsync()
    {
        var builder = new SqlConnectionStringBuilder(_connectionString);
        var dbName = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync();

        const string sql = @"
            IF DB_ID(@name) IS NULL
            BEGIN
                DECLARE @stmt nvarchar(300) = N'CREATE DATABASE ' + QUOTENAME(@name);
                EXEC(@stmt);
            END";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@name", dbName);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task CreateTablesAndSeedAsync()
    {
        const string schema = @"
            IF OBJECT_ID('dbo.Products', 'U') IS NULL
            CREATE TABLE dbo.Products (
                Id          INT IDENTITY(1,1) PRIMARY KEY,
                Name        NVARCHAR(100) NOT NULL,
                Category    NVARCHAR(50)  NOT NULL,
                Price       DECIMAL(18,2) NOT NULL CHECK (Price > 0),
                Stock       INT           NOT NULL CHECK (Stock >= 0),
                CreatedAt   DATETIME2     NOT NULL DEFAULT SYSUTCDATETIME()
            );

            IF OBJECT_ID('dbo.Orders', 'U') IS NULL
            CREATE TABLE dbo.Orders (
                Id          INT IDENTITY(1,1) PRIMARY KEY,
                ProductId   INT NOT NULL REFERENCES dbo.Products(Id),
                Quantity    INT NOT NULL CHECK (Quantity > 0),
                OrderDate   DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
            );";

        const string seed = @"
            IF NOT EXISTS (SELECT 1 FROM dbo.Products)
            INSERT INTO dbo.Products (Name, Category, Price, Stock) VALUES
                (N'Wireless Mouse',        N'Electronics', 799.00,  50),
                (N'Mechanical Keyboard',   N'Electronics', 3499.00, 25),
                (N'USB-C Hub',             N'Electronics', 1599.00, 40),
                (N'Notebook A5 (Pack of 5)', N'Stationery', 249.00, 120),
                (N'Gel Pen Set',           N'Stationery',  149.00, 200),
                (N'Desk Lamp',             N'Home',        1299.00, 30),
                (N'Water Bottle 1L',       N'Home',        399.00,  75);";

        // connect to the real database now (the first connection was to master)
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        await using (var cmd = new SqlCommand(schema, conn))
            await cmd.ExecuteNonQueryAsync();

        await using (var cmd = new SqlCommand(seed, conn))
        {
            var inserted = await cmd.ExecuteNonQueryAsync();
            if (inserted > 0)
                _logger.LogInformation("Seeded {Count} sample products.", inserted);
        }
    }
}
