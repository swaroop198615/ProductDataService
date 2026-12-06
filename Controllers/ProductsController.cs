using Microsoft.AspNetCore.Mvc;
using ProductDataService.Models;
using ProductDataService.Services;

namespace ProductDataService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly IProductService _service;

    public ProductsController(IProductService service)
    {
        _service = service;
    }

    // GET api/products?category=Electronics
    [HttpGet]
    public async Task<ActionResult<List<Product>>> GetAll([FromQuery] string? category)
    {
        var (items, fromCache) = await _service.GetAllAsync(category);
        SetCacheHeader(fromCache);
        return Ok(items);
    }

    // GET api/products/3
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Product>> GetById(int id)
    {
        var (item, fromCache) = await _service.GetByIdAsync(id);
        if (item is null)
            return NotFound(new { message = $"Product {id} was not found." });

        SetCacheHeader(fromCache);
        return Ok(item);
    }

    // GET api/products/summary
    [HttpGet("summary")]
    public async Task<ActionResult<List<CategorySummary>>> GetSummary()
    {
        var (items, fromCache) = await _service.GetSummaryAsync();
        SetCacheHeader(fromCache);
        return Ok(items);
    }

    // POST api/products
    [HttpPost]
    public async Task<ActionResult<Product>> Create(ProductRequest request)
    {
        var created = await _service.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    // PUT api/products/3
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ProductRequest request)
    {
        var updated = await _service.UpdateAsync(id, request);
        return updated ? NoContent() : NotFound(new { message = $"Product {id} was not found." });
    }

    // DELETE api/products/3
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _service.DeleteAsync(id);
        return deleted ? NoContent() : NotFound(new { message = $"Product {id} was not found." });
    }

    // POST api/products/3/orders   { "quantity": 2 }
    [HttpPost("{id:int}/orders")]
    public async Task<IActionResult> PlaceOrder(int id, OrderRequest request)
    {
        var result = await _service.PlaceOrderAsync(id, request.Quantity);

        return result.Status switch
        {
            OrderStatus.Placed => Ok(new { orderId = result.OrderId, message = result.Message }),
            OrderStatus.ProductNotFound => NotFound(new { message = result.Message }),
            _ => Conflict(new { message = result.Message })
        };
    }

    // POST api/products/discount   { "category": "Electronics", "percent": 10 }
    [HttpPost("discount")]
    public async Task<IActionResult> ApplyDiscount(DiscountRequest request)
    {
        var rows = await _service.ApplyDiscountAsync(request.Category, request.Percent);
        if (rows == 0)
            return NotFound(new { message = $"No products found in category '{request.Category}'." });

        return Ok(new { updatedProducts = rows });
    }

    // DELETE api/products/cache
    [HttpDelete("cache")]
    public IActionResult ClearCache()
    {
        _service.ClearCache();
        return NoContent();
    }

    private void SetCacheHeader(bool fromCache)
    {
        Response.Headers["X-Cache"] = fromCache ? "HIT" : "MISS";
    }
}
