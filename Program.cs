using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ProductDataService.Data;
using ProductDataService.Models;
using ProductDataService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<CacheSettings>(builder.Configuration.GetSection("Cache"));
builder.Services.AddMemoryCache();

// the repository holds no state (it just opens a new connection per call),
// and the service owns the cache, so both can be singletons
builder.Services.AddSingleton<IProductRepository, ProductRepository>();
builder.Services.AddSingleton<IProductService, ProductService>();
builder.Services.AddSingleton<DbInitializer>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

await app.Services.GetRequiredService<DbInitializer>().InitializeAsync();

// anything unhandled (e.g. database down) becomes a clean 500 instead of a stack trace
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    app.Logger.LogError(error, "Unhandled exception");

    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new ProblemDetails
    {
        Status = 500,
        Title = "Something went wrong while processing the request."
    });
}));

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();
app.MapGet("/", () => Results.Redirect("/swagger"));

app.Run();
