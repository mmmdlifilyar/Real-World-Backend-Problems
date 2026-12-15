namespace Outbox.Api.Services;

public interface IMessagePublisher
{
    Task PublishAsync(Guid messageId, string messageType, string payload, CancellationToken cancellationToken);
}
