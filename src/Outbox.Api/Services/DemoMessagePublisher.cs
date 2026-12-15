using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Outbox.Api.Contracts;
using Outbox.Api.Data;

namespace Outbox.Api.Services;

// İlk göndərişdə qəsdən xəta yaradır, növbəti cəhdlərdə mesajı demo alıcısına ötürür.
public sealed class DemoMessagePublisher(
    IDbContextFactory<AppDbContext> contextFactory,
    TimeProvider timeProvider,
    ILogger<DemoMessagePublisher> logger) : IMessagePublisher
{
    private readonly ConcurrentDictionary<Guid, int> _attempts = new();

    public async Task PublishAsync(
        Guid messageId,
        string messageType,
        string payload,
        CancellationToken cancellationToken)
    {
        var attempt = _attempts.AddOrUpdate(messageId, 1, (_, previous) => previous + 1);
        if (attempt == 1)
            throw new HttpRequestException("Demo xətası: bildiriş servisi müvəqqəti əlçatmazdır.");

        if (messageType != nameof(OrderPlacedMessage))
            throw new InvalidOperationException($"Dəstəklənməyən mesaj növü: {messageType}");

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var consumer = new NotificationConsumer(db, timeProvider);
        await consumer.HandleAsync(messageId, payload, cancellationToken);

        logger.LogInformation("{MessageId} mesajı demo alıcısına çatdırıldı.", messageId);
    }
}
