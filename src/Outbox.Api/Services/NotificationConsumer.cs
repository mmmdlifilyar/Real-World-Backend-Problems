using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Outbox.Api.Contracts;
using Outbox.Api.Data;
using Outbox.Api.Models;

namespace Outbox.Api.Services;

public sealed class NotificationConsumer(AppDbContext db, TimeProvider timeProvider)
{
    // true: yeni mesaj emal olundu; false: eyni mesaj artıq qəbul edilmişdi.
    public async Task<bool> HandleAsync(
        Guid messageId,
        string payload,
        CancellationToken cancellationToken)
    {
        if (await db.InboxMessages.AnyAsync(x => x.MessageId == messageId, cancellationToken))
            return false;

        var message = JsonSerializer.Deserialize<OrderPlacedMessage>(payload)
            ?? throw new InvalidOperationException("OrderPlaced payload oxunmadı.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        db.InboxMessages.Add(new InboxMessage
        {
            MessageId = messageId,
            ProcessedAtUtc = now
        });
        db.NotificationReceipts.Add(new NotificationReceipt
        {
            MessageId = messageId,
            OrderId = message.OrderId,
            CreatedAtUtc = now
        });

        // Marker və biznes nəticəsi birlikdə yazılır ki, təkrar mesaj iki nəticə yaratmasın.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
