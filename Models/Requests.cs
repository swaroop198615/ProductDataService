using System.ComponentModel.DataAnnotations;

namespace ProductDataService.Models;

public class ProductRequest
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string Category { get; set; } = string.Empty;

    [Range(0.01, 1000000)]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue)]
    public int Stock { get; set; }
}

public class OrderRequest
{
    [Range(1, 10000)]
    public int Quantity { get; set; }
}

public class DiscountRequest
{
    [Required, StringLength(50)]
    public string Category { get; set; } = string.Empty;

    // anything above 90% is almost certainly a typo
    [Range(0.01, 90)]
    public decimal Percent { get; set; }
}
