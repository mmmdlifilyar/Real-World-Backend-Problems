using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Outbox.Api.Contracts;
using Outbox.Api.Data;
using Outbox.Api.Models;

namespace Outbox.Api.Services;

public sealed class OrderService(AppDbContext db)
{
    public async Task<OrderResponse> CreateAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var order = new Order
        {
            ProductId = request.ProductId,
            Quantity = request.Quantity,
            CreatedAtUtc = now
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken); // DB-generated OrderId alınır.

        var messageId = Guid.NewGuid();
        var message = new OrderPlacedMessage(
            messageId, order.Id, order.ProductId, order.Quantity, now);

        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = messageId,
            Type = nameof(OrderPlacedMessage),
            Payload = JsonSerializer.Serialize(message),
            CreatedAtUtc = now
        });

        // Hər iki SaveChanges eyni açıq transaction daxilindədir.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new OrderResponse(order.Id, order.ProductId, order.Quantity, order.CreatedAtUtc);
    }

    public async Task<OrderResponse?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        return order is null
            ? null
            : new OrderResponse(order.Id, order.ProductId, order.Quantity, order.CreatedAtUtc);
    }
}
