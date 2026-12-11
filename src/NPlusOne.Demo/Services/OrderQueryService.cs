using Microsoft.EntityFrameworkCore;
using NPlusOne.Demo.Data;
using NPlusOne.Demo.Models;

namespace NPlusOne.Demo.Services;

public sealed class OrderQueryService(AppDbContext db)
{
    // Qəsdən problemli nümunə: ilkin sorğu + hər sifariş üçün müştəri sorğusu.
    public async Task<IReadOnlyList<OrderSummaryDto>> GetWithNPlusOneAsync(CancellationToken cancellationToken = default)
    {
        var orders = await db.Orders.AsNoTracking().OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var result = new List<OrderSummaryDto>(orders.Count);
        foreach (var order in orders)
        {
            var customer = await db.Customers.AsNoTracking()
                .SingleAsync(x => x.Id == order.CustomerId, cancellationToken);
            result.Add(new OrderSummaryDto(order.Id, order.CreatedAt, customer.FullName, 0m));
        }
        return result;
    }

    // Yalnız lazım olan sütunlar DTO-ya proyeksiya edilir; EF Core bir SQL sorğusu yaradır.
    public Task<List<OrderSummaryDto>> GetProjectedAsync(CancellationToken cancellationToken = default) =>
        db.Orders.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new OrderSummaryDto(
                x.Id, x.CreatedAt, x.Customer.FullName,
                x.OrderItems.Sum(item => (decimal?)item.Price) ?? 0m))
            .ToListAsync(cancellationToken);
}

