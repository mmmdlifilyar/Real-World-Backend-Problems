using Microsoft.EntityFrameworkCore;
using NPlusOne.Demo.Models;

namespace NPlusOne.Demo.Data;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.EnsureCreatedAsync(cancellationToken);
        if (await db.Orders.AnyAsync(cancellationToken))
            return;

        var customers = Enumerable.Range(1, 3)
            .Select(i => new Customer { FullName = $"Müştəri {i}" }).ToArray();
        db.Customers.AddRange(customers);
        for (var i = 1; i <= 12; i++)
        {
            var order = new Order { CreatedAt = DateTime.UtcNow.AddDays(-i), Customer = customers[(i - 1) % customers.Length] };
            order.OrderItems.Add(new OrderItem { ProductName = "Məhsul A", Price = 25m });
            order.OrderItems.Add(new OrderItem { ProductName = "Məhsul B", Price = 10m });
            db.Orders.Add(order);
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}

