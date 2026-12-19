using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace CacheInvalidation.Api;

public sealed class ProductService(ProductsDbContext db, IDistributedCache cache)
{
    public static string CacheKey(int id) => $"product:{id}";

    public async Task<ProductResponse?> GetAsync(int id, CancellationToken ct = default)
    {
        var key = CacheKey(id);
        var cached = await cache.GetStringAsync(key, ct);
        if (cached is not null)
            return JsonSerializer.Deserialize<ProductResponse>(cached);

        var product = await db.Products.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProductResponse(p.Id, p.Name, p.Price))
            .SingleOrDefaultAsync(ct);

        if (product is null) return null;

        await cache.SetStringAsync(key, JsonSerializer.Serialize(product), new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
        }, ct);
        return product;
    }

    public async Task<bool> UpdatePriceAsync(int id, decimal price, CancellationToken ct = default)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (product is null) return false;

        product.Price = price;
        db.CacheInvalidationMessages.Add(new CacheInvalidationMessage
        {
            Id = Guid.NewGuid(),
            CacheKey = CacheKey(id),
            CreatedAtUtc = DateTime.UtcNow
        });

        // One relational SaveChanges transaction persists both changes.
        await db.SaveChangesAsync(ct);
        return true;
    }
}
