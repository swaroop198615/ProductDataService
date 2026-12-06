# Product Data Service

An ASP.NET Core Web API (.NET 8) backed by SQL Server, using plain ADO.NET for all
data access (no Entity Framework), with in-memory caching on the read endpoints.

## What it covers

| Requirement | Where |
|---|---|
| Connected model (`SqlConnection`, `SqlCommand`, `SqlDataReader`) | `Data/ProductRepository.cs` – CRUD methods |
| Disconnected model (`SqlDataAdapter`, `DataSet`) | `ApplyCategoryDiscountAsync`, `GetCategorySummaryAsync` |
| Parameterized queries (no string-built SQL with user input) | every command in the repository |
| Transactions | `PlaceOrderAsync` (stock + order row) and the discount update |
| Web API endpoints returning JSON | `Controllers/ProductsController.cs` |
| Memory cache with configurable expiry | `Services/ProductService.cs`, settings in `appsettings.json` |

## Requirements

- .NET 8 SDK
- SQL Server or SQL Server LocalDB (installed with Visual Studio)

If you are not using LocalDB, change `ConnectionStrings:DefaultConnection` in `appsettings.json`.

## Run

```
dotnet restore
dotnet run
```

The database, tables and sample data are created automatically on the first start.
Then open the URL printed in the console (e.g. `https://localhost:7xxx/swagger`) to try the endpoints.

## Endpoints

| Method | URL | Description |
|---|---|---|
| GET | `/api/products?category=Home` | List products (optional category filter) |
| GET | `/api/products/{id}` | Get one product |
| GET | `/api/products/summary` | Per-category totals (built from a DataSet) |
| POST | `/api/products` | Create a product |
| PUT | `/api/products/{id}` | Update a product |
| DELETE | `/api/products/{id}` | Delete a product |
| POST | `/api/products/{id}/orders` | Place an order, body `{ "quantity": 2 }` (transaction) |
| POST | `/api/products/discount` | Discount a whole category, body `{ "category": "Home", "percent": 10 }` (DataAdapter) |
| DELETE | `/api/products/cache` | Clear the cache manually |

## Caching

Read endpoints are cached in `IMemoryCache`. Expiry times (in minutes) are set in
`appsettings.json` under `Cache`:

```json
"Cache": { "ProductListMinutes": 5, "ProductByIdMinutes": 10, "SummaryMinutes": 2 }
```

Each read response has an `X-Cache` header (`MISS` the first time, `HIT` afterwards) so you
can see it working. Any create / update / delete / order / discount clears the cache so
stale data is never returned.

## Quick test sequence

1. `GET /api/products` → `X-Cache: MISS`
2. `GET /api/products` again → `X-Cache: HIT`
3. `POST /api/products/1/orders` with `{ "quantity": 5 }`
4. `GET /api/products/1` → stock is lower, header is `MISS` again
5. `POST /api/products/1/orders` with `{ "quantity": 99999 }` → 409 (not enough stock), nothing changes in the database
