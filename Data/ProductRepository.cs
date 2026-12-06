using System.Data;
using Microsoft.Data.SqlClient;
using ProductDataService.Models;

namespace ProductDataService.Data;

public class ProductRepository : IProductRepository
{
    private const string SelectColumns = "Id, Name, Category, Price, Stock, CreatedAt";

    private readonly string _connectionString;

    public ProductRepository(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
    }

    // ------------------------------------------------------------------
    // Connected model: open a connection, run a command, read with a reader
    // ------------------------------------------------------------------

    public async Task<List<Product>> GetAllAsync(string? category)
    {
        var products = new List<Product>();

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(
            $"SELECT {SelectColumns} FROM Products " +
            "WHERE (@category IS NULL OR Category = @category) ORDER BY Name", conn);

        cmd.Parameters.Add("@category", SqlDbType.NVarChar, 50).Value =
            (object?)category ?? DBNull.Value;

        await conn.OpenAsync();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            products.Add(MapProduct(reader));
        }

        return products;
    }

    public async Task<Product?> GetByIdAsync(int id)
    {
        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(
            $"SELECT {SelectColumns} FROM Products WHERE Id = @id", conn);
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;

        await conn.OpenAsync();
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapProduct(reader) : null;
    }

    public async Task<Product> AddAsync(ProductRequest request)
    {
        const string sql = @"
            INSERT INTO Products (Name, Category, Price, Stock)
            OUTPUT INSERTED.Id, INSERTED.CreatedAt
            VALUES (@name, @category, @price, @stock)";

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        AddProductParameters(cmd, request);

        await conn.OpenAsync();
        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();

        return new Product
        {
            Id = reader.GetInt32(0),
            CreatedAt = reader.GetDateTime(1),
            Name = request.Name,
            Category = request.Category,
            Price = request.Price,
            Stock = request.Stock
        };
    }

    public async Task<bool> UpdateAsync(int id, ProductRequest request)
    {
        const string sql = @"
            UPDATE Products
            SET Name = @name, Category = @category, Price = @price, Stock = @stock
            WHERE Id = @id";

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        AddProductParameters(cmd, request);
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand("DELETE FROM Products WHERE Id = @id", conn);
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    /// <summary>
    /// Reduces stock and records the order. Both statements run in one
    /// transaction so we never end up with stock removed but no order row
    /// (or the other way round).
    /// </summary>
    public async Task<OrderResult> PlaceOrderAsync(int productId, int quantity)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

        try
        {
            // the "Stock >= @qty" check and the update happen in a single
            // statement, so two people ordering at once can't oversell
            await using var updateCmd = new SqlCommand(
                "UPDATE Products SET Stock = Stock - @qty WHERE Id = @id AND Stock >= @qty",
                conn, tx);
            updateCmd.Parameters.Add("@qty", SqlDbType.Int).Value = quantity;
            updateCmd.Parameters.Add("@id", SqlDbType.Int).Value = productId;

            if (await updateCmd.ExecuteNonQueryAsync() == 0)
            {
                // find out why it failed so the API can answer properly
                await using var existsCmd = new SqlCommand(
                    "SELECT COUNT(1) FROM Products WHERE Id = @id", conn, tx);
                existsCmd.Parameters.Add("@id", SqlDbType.Int).Value = productId;
                var exists = (int)(await existsCmd.ExecuteScalarAsync())! > 0;

                await tx.RollbackAsync();
                return exists
                    ? new OrderResult { Status = OrderStatus.InsufficientStock, Message = "Not enough stock for this order." }
                    : new OrderResult { Status = OrderStatus.ProductNotFound, Message = "Product does not exist." };
            }

            await using var insertCmd = new SqlCommand(
                "INSERT INTO Orders (ProductId, Quantity) OUTPUT INSERTED.Id VALUES (@id, @qty)",
                conn, tx);
            insertCmd.Parameters.Add("@id", SqlDbType.Int).Value = productId;
            insertCmd.Parameters.Add("@qty", SqlDbType.Int).Value = quantity;
            var orderId = (int)(await insertCmd.ExecuteScalarAsync())!;

            await tx.CommitAsync();
            return new OrderResult { Status = OrderStatus.Placed, OrderId = orderId, Message = "Order placed." };
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    // ------------------------------------------------------------------
    // Disconnected model: fill a DataSet, change it in memory, push back
    // ------------------------------------------------------------------

    /// <summary>
    /// Loads every product in a category into a DataSet, lowers the price
    /// of each row in memory, then sends only the changed rows back with
    /// SqlDataAdapter.Update inside a transaction.
    /// </summary>
    public async Task<int> ApplyCategoryDiscountAsync(string category, decimal percent)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

        try
        {
            var selectCmd = new SqlCommand(
                $"SELECT {SelectColumns} FROM Products WHERE Category = @category", conn, tx);
            selectCmd.Parameters.Add("@category", SqlDbType.NVarChar, 50).Value = category;

            var updateCmd = new SqlCommand(
                "UPDATE Products SET Price = @price WHERE Id = @id", conn, tx);
            updateCmd.Parameters.Add("@price", SqlDbType.Decimal, 0, "Price");
            updateCmd.Parameters["@price"].Precision = 18;
            updateCmd.Parameters["@price"].Scale = 2;
            updateCmd.Parameters.Add("@id", SqlDbType.Int, 0, "Id");
            // the adapter reads these values from the DataRow, not from us
            updateCmd.UpdatedRowSource = UpdateRowSource.None;

            using var adapter = new SqlDataAdapter(selectCmd)
            {
                UpdateCommand = updateCmd
            };

            var dataSet = new DataSet();
            // Fill/Update are synchronous, which is fine - the "disconnected"
            // part is all the in-memory work between the two calls.
            adapter.Fill(dataSet, "Products");
            var table = dataSet.Tables["Products"]!;

            var factor = 1 - (percent / 100m);
            foreach (DataRow row in table.Rows)
            {
                var current = (decimal)row["Price"];
                row["Price"] = Math.Round(current * factor, 2, MidpointRounding.AwayFromZero);
            }

            var changed = adapter.Update(dataSet, "Products");
            await tx.CommitAsync();
            return changed;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    /// <summary>
    /// Pulls all products into a DataSet once and builds the per-category
    /// numbers in memory instead of running a GROUP BY for each question.
    /// </summary>
    public async Task<List<CategorySummary>> GetCategorySummaryAsync()
    {
        await using var conn = new SqlConnection(_connectionString);
        using var adapter = new SqlDataAdapter(
            $"SELECT {SelectColumns} FROM Products", conn);

        var dataSet = new DataSet();
        // no explicit Open(): the adapter opens and closes the connection itself
        await Task.Run(() => adapter.Fill(dataSet, "Products"));

        return dataSet.Tables["Products"]!.AsEnumerable()
            .GroupBy(r => r.Field<string>("Category")!)
            .Select(g => new CategorySummary
            {
                Category = g.Key,
                ProductCount = g.Count(),
                TotalStock = g.Sum(r => r.Field<int>("Stock")),
                AveragePrice = Math.Round(g.Average(r => r.Field<decimal>("Price")), 2),
                InventoryValue = g.Sum(r => r.Field<decimal>("Price") * r.Field<int>("Stock"))
            })
            .OrderBy(s => s.Category)
            .ToList();
    }

    // ------------------------------------------------------------------
    // helpers
    // ------------------------------------------------------------------

    private static void AddProductParameters(SqlCommand cmd, ProductRequest request)
    {
        cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = request.Name;
        cmd.Parameters.Add("@category", SqlDbType.NVarChar, 50).Value = request.Category;

        var price = cmd.Parameters.Add("@price", SqlDbType.Decimal);
        price.Precision = 18;
        price.Scale = 2;
        price.Value = request.Price;

        cmd.Parameters.Add("@stock", SqlDbType.Int).Value = request.Stock;
    }

    private static Product MapProduct(SqlDataReader r) => new()
    {
        Id = r.GetInt32(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        Category = r.GetString(r.GetOrdinal("Category")),
        Price = r.GetDecimal(r.GetOrdinal("Price")),
        Stock = r.GetInt32(r.GetOrdinal("Stock")),
        CreatedAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
    };
}
