using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using ProductDataService.Data;
using ProductDataService.Models;

namespace ProductDataService.Services;

public interface IProductService
{
    Task<(List<Product> Items, bool FromCache)> GetAllAsync(string? category);
    Task<(Product? Item, bool FromCache)> GetByIdAsync(int id);
    Task<(List<CategorySummary> Items, bool FromCache)> GetSummaryAsync();
    Task<Product> CreateAsync(ProductRequest request);
    Task<bool> UpdateAsync(int id, ProductRequest request);
    Task<bool> DeleteAsync(int id);
    Task<OrderResult> PlaceOrderAsync(int productId, int quantity);
    Task<int> ApplyDiscountAsync(string category, decimal percent);
    void ClearCache();
}

/// <summary>
/// Sits between the controller and the repository and decides what gets
/// cached. Reads are cached with a configurable expiry; any write clears
/// the cached entries so callers never see stale data after a change.
/// </summary>
public class ProductService : IProductService
{
    private readonly IProductRepository _repo;
    private readonly IMemoryCache _cache;
    private readonly CacheSettings _settings;

    // Every cache entry is tied to this token. Cancelling it evicts them all
    // at once, which is simpler than tracking each key (the list is cached
    // per category, so there is no single key to remove).
    private CancellationTokenSource _resetToken = new();

    public ProductService(IProductRepository repo, IMemoryCache cache, IOptions<CacheSettings> settings)
    {
        _repo = repo;
        _cache = cache;
        _settings = settings.Value;
    }

    public async Task<(List<Product> Items, bool FromCache)> GetAllAsync(string? category)
    {
        var key = $"products:list:{category?.ToLowerInvariant() ?? "all"}";
        if (_cache.TryGetValue(key, out List<Product>? cached) && cached is not null)
            return (cached, true);

        var products = await _repo.GetAllAsync(category);
        _cache.Set(key, products, BuildOptions(_settings.ProductListMinutes));
        return (products, false);
    }

    public async Task<(Product? Item, bool FromCache)> GetByIdAsync(int id)
    {
        var key = $"products:id:{id}";
        if (_cache.TryGetValue(key, out Product? cached) && cached is not null)
            return (cached, true);

        var product = await _repo.GetByIdAsync(id);
        if (product is not null)   // don't cache misses, the product may be created a second later
            _cache.Set(key, product, BuildOptions(_settings.ProductByIdMinutes));

        return (product, false);
    }

    public async Task<(List<CategorySummary> Items, bool FromCache)> GetSummaryAsync()
    {
        const string key = "products:summary";
        if (_cache.TryGetValue(key, out List<CategorySummary>? cached) && cached is not null)
            return (cached, true);

        var summary = await _repo.GetCategorySummaryAsync();
        _cache.Set(key, summary, BuildOptions(_settings.SummaryMinutes));
        return (summary, false);
    }

    public async Task<Product> CreateAsync(ProductRequest request)
    {
        var product = await _repo.AddAsync(request);
        ClearCache();
        return product;
    }

    public async Task<bool> UpdateAsync(int id, ProductRequest request)
    {
        var updated = await _repo.UpdateAsync(id, request);
        if (updated) ClearCache();
        return updated;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var deleted = await _repo.DeleteAsync(id);
        if (deleted) ClearCache();
        return deleted;
    }

    public async Task<OrderResult> PlaceOrderAsync(int productId, int quantity)
    {
        var result = await _repo.PlaceOrderAsync(productId, quantity);
        if (result.Status == OrderStatus.Placed) ClearCache();   // stock changed
        return result;
    }

    public async Task<int> ApplyDiscountAsync(string category, decimal percent)
    {
        var rows = await _repo.ApplyCategoryDiscountAsync(category, percent);
        if (rows > 0) ClearCache();
        return rows;
    }

    public void ClearCache()
    {
        var old = Interlocked.Exchange(ref _resetToken, new CancellationTokenSource());
        old.Cancel();
        old.Dispose();
    }

    private MemoryCacheEntryOptions BuildOptions(int minutes)
    {
        return new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(minutes))
            .AddExpirationToken(new CancellationChangeToken(_resetToken.Token));
    }
}
