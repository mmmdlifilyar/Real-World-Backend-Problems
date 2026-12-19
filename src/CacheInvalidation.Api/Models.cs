using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CacheInvalidation.Api;

public sealed class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
}

public sealed class CacheInvalidationMessage
{
    public Guid Id { get; set; }
    public required string CacheKey { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
}

public sealed record ProductResponse(int Id, string Name, decimal Price);

public sealed class UpdatePriceRequest
{
    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Price { get; init; }
}

public sealed class ProductsDbContext(DbContextOptions<ProductsDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<CacheInvalidationMessage> CacheInvalidationMessages => Set<CacheInvalidationMessage>();
}
