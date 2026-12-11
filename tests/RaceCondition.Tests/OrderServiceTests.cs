using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RaceCondition.Demo.Data;
using RaceCondition.Demo.Models;
using RaceCondition.Demo.Services;
using Xunit;

namespace RaceCondition.Tests;

public sealed class OrderServiceTests
{
    [Fact]
    public async Task Conditional_update_accepts_only_one_order_when_stock_is_one()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(connection).Options;

        int productId;
        await using (var setup = new InventoryDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
            var product = new Product { Name = "One remaining", Stock = 1 };
            setup.Products.Add(product);
            await setup.SaveChangesAsync();
            productId = product.Id;
        }

        OrderResult first;
        await using (var request = new InventoryDbContext(options))
            first = await new OrderService(request).CreateOrderSafelyAsync(productId, 1);

        OrderResult second;
        await using (var request = new InventoryDbContext(options))
            second = await new OrderService(request).CreateOrderSafelyAsync(productId, 1);

        Assert.True(first.Accepted);
        Assert.False(second.Accepted);

        await using var verification = new InventoryDbContext(options);
        Assert.Equal(0, await verification.Products.Where(x => x.Id == productId).Select(x => x.Stock).SingleAsync());
        Assert.Equal(1, await verification.Orders.CountAsync(x => x.ProductId == productId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Rejects_non_positive_quantity(int quantity)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite(connection).Options;
        await using var db = new InventoryDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Products.Add(new Product { Name = "Item", Stock = 3 });
        await db.SaveChangesAsync();

        var result = await new OrderService(db).CreateOrderSafelyAsync(1, quantity);

        Assert.False(result.Accepted);
        Assert.Equal(3, await db.Products.Select(x => x.Stock).SingleAsync());
        Assert.Empty(await db.Orders.ToListAsync());
    }
}
