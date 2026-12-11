using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NPlusOne.Demo.Data;
using NPlusOne.Demo.Models;
using NPlusOne.Demo.Services;
using Xunit;

namespace NPlusOne.Tests;

public sealed class OrderQueryTests
{
    [Fact]
    public async Task N_plus_one_executes_one_query_per_order_plus_initial_query()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var counter = new QueryCountingInterceptor();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).AddInterceptors(counter).Options;
        await using var db = new AppDbContext(options);
        await SeedAsync(db);
        counter.Reset();
        var result = await new OrderQueryService(db).GetWithNPlusOneAsync();
        Assert.Equal(3, result.Count);
        Assert.Equal(4, counter.CommandCount);
    }

    [Fact]
    public async Task Projection_returns_correct_data_in_one_query()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var counter = new QueryCountingInterceptor();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).AddInterceptors(counter).Options;
        await using var db = new AppDbContext(options);
        await SeedAsync(db);
        counter.Reset();
        var result = await new OrderQueryService(db).GetProjectedAsync();
        Assert.Equal(3, result.Count);
        Assert.Equal(new[] { "Aysel Əliyeva", "Murad Məmmədov", "Nigar Həsənova" }, result.Select(x => x.CustomerName));
        Assert.All(result, order => Assert.Equal(35m, order.Total));
        Assert.Equal(1, counter.CommandCount);
    }

    private static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        var names = new[] { "Aysel Əliyeva", "Murad Məmmədov", "Nigar Həsənova" };
        for (var i = 0; i < names.Length; i++)
        {
            var customer = new Customer { FullName = names[i] };
            var order = new Order { CreatedAt = new DateTime(2026, 1, i + 1), Customer = customer };
            order.OrderItems.Add(new OrderItem { ProductName = "Kitab", Price = 20m });
            order.OrderItems.Add(new OrderItem { ProductName = "Qələm", Price = 15m });
            db.Orders.Add(order);
        }
        await db.SaveChangesAsync();
    }
}

