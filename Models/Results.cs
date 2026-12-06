namespace ProductDataService.Models;

public enum OrderStatus
{
    Placed,
    ProductNotFound,
    InsufficientStock
}

public class OrderResult
{
    public OrderStatus Status { get; set; }
    public int? OrderId { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class CategorySummary
{
    public string Category { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int TotalStock { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal InventoryValue { get; set; }
}

public class CacheSettings
{
    public int ProductListMinutes { get; set; } = 5;
    public int ProductByIdMinutes { get; set; } = 10;
    public int SummaryMinutes { get; set; } = 2;
}
