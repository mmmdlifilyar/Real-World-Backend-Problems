using CacheInvalidation.Api;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddDbContext<ProductsDbContext>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("Products") ?? "Data Source=cache-products.db"));
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
    options.InstanceName = "CacheInvalidationDemo:";
});
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<CacheInvalidationProcessor>();
builder.Services.AddHostedService<CacheInvalidationWorker>();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProductsDbContext>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Products.AnyAsync())
    {
        db.Products.Add(new Product { Id = 42, Name = "Laptop", Price = 100m });
        await db.SaveChangesAsync();
    }
}
app.MapControllers();
app.Run();
