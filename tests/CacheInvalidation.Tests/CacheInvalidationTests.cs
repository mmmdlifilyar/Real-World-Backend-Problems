using CacheInvalidation.Api;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CacheInvalidation.Tests;

public sealed class CacheInvalidationTests
{
    [Fact]
    public async Task CacheAside_ReadsCachedValue_ThenRefreshesAfterInvalidation()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = new ProductService(fixture.Db, fixture.Cache);

        var initial = await service.GetAsync(42);
        Assert.Equal(100m, initial!.Price);
        Assert.NotNull(await fixture.Cache.GetStringAsync(ProductService.CacheKey(42)));

        Assert.True(await service.UpdatePriceAsync(42, 150m));
        Assert.Equal(150m, (await fixture.Db.Products.AsNoTracking().SingleAsync()).Price);
        Assert.Equal(100m, (await service.GetAsync(42))!.Price);
        Assert.Single(await fixture.Db.CacheInvalidationMessages.ToListAsync());

        await fixture.Processor.ProcessAsync();
        Assert.Null(await fixture.Cache.GetStringAsync(ProductService.CacheKey(42)));
        Assert.Equal(150m, (await service.GetAsync(42))!.Price);
        Assert.NotNull((await fixture.Db.CacheInvalidationMessages.SingleAsync()).ProcessedAtUtc);
    }

    [Fact]
    public async Task FailedRemoval_RemainsPending_AndCanBeRetried()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = new ProductService(fixture.Db, fixture.Cache);
        await service.GetAsync(42);
        await service.UpdatePriceAsync(42, 150m);
        fixture.Cache.FailRemoval = true;

        await fixture.Processor.ProcessAsync();
        Assert.Null((await fixture.Db.CacheInvalidationMessages.SingleAsync()).ProcessedAtUtc);
        Assert.NotNull(await fixture.Cache.GetStringAsync(ProductService.CacheKey(42)));

        fixture.Cache.FailRemoval = false;
        await fixture.Processor.ProcessAsync();
        Assert.NotNull((await fixture.Db.CacheInvalidationMessages.SingleAsync()).ProcessedAtUtc);
        Assert.Null(await fixture.Cache.GetStringAsync(ProductService.CacheKey(42)));
    }

    [Fact]
    public async Task MissingProduct_DoesNotCreateInvalidation()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = new ProductService(fixture.Db, fixture.Cache);
        Assert.Null(await service.GetAsync(99));
        Assert.False(await service.UpdatePriceAsync(99, 150m));
        Assert.Empty(await fixture.Db.CacheInvalidationMessages.ToListAsync());
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection connection;
        private readonly ServiceProvider services;
        public ProductsDbContext Db { get; }
        public TestCache Cache { get; }
        public CacheInvalidationProcessor Processor => new(Db, Cache, NullLogger<CacheInvalidationProcessor>.Instance);

        private Fixture(SqliteConnection connection, ServiceProvider services, ProductsDbContext db)
        {
            this.connection = connection;
            this.services = services;
            Db = db;
            Cache = new TestCache(services.GetRequiredService<IDistributedCache>());
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<ProductsDbContext>().UseSqlite(connection).Options;
            var db = new ProductsDbContext(options);
            await db.Database.EnsureCreatedAsync();
            db.Products.Add(new Product { Id = 42, Name = "Laptop", Price = 100m });
            await db.SaveChangesAsync();
            var services = new ServiceCollection().AddDistributedMemoryCache().BuildServiceProvider();
            return new Fixture(connection, services, db);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await services.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private sealed class TestCache(IDistributedCache inner) : IDistributedCache
    {
        public bool FailRemoval { get; set; }
        public byte[]? Get(string key) => inner.Get(key);
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => inner.GetAsync(key, token);
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => inner.Set(key, value, options);
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
            => inner.SetAsync(key, value, options, token);
        public void Refresh(string key) => inner.Refresh(key);
        public Task RefreshAsync(string key, CancellationToken token = default) => inner.RefreshAsync(key, token);
        public void Remove(string key) => inner.Remove(key);
        public Task RemoveAsync(string key, CancellationToken token = default)
            => FailRemoval ? Task.FromException(new IOException("Simulated cache failure")) : inner.RemoveAsync(key, token);
    }
}
