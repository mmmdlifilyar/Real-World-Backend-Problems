using Microsoft.EntityFrameworkCore;
using RaceCondition.Demo.Data;
using RaceCondition.Demo.Models;

namespace RaceCondition.Demo.Services;

public sealed class OrderService(InventoryDbContext db)
{
    // Problematic: the read and the later write are separate operations.
    // Two requests may both read the same stock value and both pass this check.
    public async Task<OrderResult> CreateOrderUnsafeAsync(int productId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity <= 0)
            return new OrderResult(false, "Miqdar sıfırdan böyük olmalıdır.");

        var product = await db.Products.SingleOrDefaultAsync(x => x.Id == productId, cancellationToken);
        if (product is null)
            return new OrderResult(false, "Məhsul tapılmadı.");

        if (product.Stock < quantity)
            return new OrderResult(false, "Stok kifayət etmir.");

        product.Stock -= quantity;
        db.Orders.Add(new CustomerOrder
        {
            ProductId = productId,
            Quantity = quantity,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        return new OrderResult(true, "Sifariş qəbul edildi (təhlükəli variant).");
    }

    // The condition and decrement happen in one SQL UPDATE. Only the request
    // that successfully changes a row may create an order.
    public async Task<OrderResult> CreateOrderSafelyAsync(int productId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity <= 0)
            return new OrderResult(false, "Miqdar sıfırdan böyük olmalıdır.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var updatedRows = await db.Products
            .Where(product => product.Id == productId && product.Stock >= quantity)
            .ExecuteUpdateAsync(update => update
                .SetProperty(product => product.Stock, product => product.Stock - quantity), cancellationToken);

        if (updatedRows == 0)
        {
            var exists = await db.Products.AnyAsync(product => product.Id == productId, cancellationToken);
            await transaction.RollbackAsync(cancellationToken);
            return new OrderResult(false, exists ? "Stok kifayət etmir." : "Məhsul tapılmadı.");
        }

        db.Orders.Add(new CustomerOrder
        {
            ProductId = productId,
            Quantity = quantity,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new OrderResult(true, "Sifariş qəbul edildi.");
    }
}
