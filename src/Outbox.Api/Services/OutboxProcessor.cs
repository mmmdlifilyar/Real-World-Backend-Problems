using Microsoft.EntityFrameworkCore;
using Outbox.Api.Data;

namespace Outbox.Api.Services;

public sealed class OutboxProcessor(
    AppDbContext db,
    IMessagePublisher publisher,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var messages = await db.OutboxMessages
            .Where(x => x.ProcessedAtUtc == null
                && (x.NextAttemptAtUtc == null || x.NextAttemptAtUtc <= now))
            .OrderBy(x => x.CreatedAtUtc)
            .Take(20)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                await publisher.PublishAsync(message.Id, message.Type, message.Payload, cancellationToken);
                message.Attempts++;
                message.ProcessedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
                message.NextAttemptAtUtc = null;
                message.LastError = null;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                message.Attempts++;
                message.LastError = exception.Message;
                var delaySeconds = Math.Min(Math.Pow(2, message.Attempts), 300);
                message.NextAttemptAtUtc = timeProvider.GetUtcNow().UtcDateTime.AddSeconds(delaySeconds);

                logger.LogWarning(exception,
                    "Outbox {MessageId} göndərilmədi; növbəti cəhd {NextAttemptAtUtc} vaxtıdır.",
                    message.Id, message.NextAttemptAtUtc);
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return messages.Count;
    }
}
