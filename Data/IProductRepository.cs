using ProductDataService.Models;

namespace ProductDataService.Data;

public interface IProductRepository
{
    // connected model (SqlConnection / SqlCommand / SqlDataReader)
    Task<List<Product>> GetAllAsync(string? category);
    Task<Product?> GetByIdAsync(int id);
    Task<Product> AddAsync(ProductRequest request);
    Task<bool> UpdateAsync(int id, ProductRequest request);
    Task<bool> DeleteAsync(int id);
    Task<OrderResult> PlaceOrderAsync(int productId, int quantity);

    // disconnected model (SqlDataAdapter / DataSet)
    Task<int> ApplyCategoryDiscountAsync(string category, decimal percent);
    Task<List<CategorySummary>> GetCategorySummaryAsync();
}
