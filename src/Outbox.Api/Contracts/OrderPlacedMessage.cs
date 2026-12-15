namespace Outbox.Api.Contracts;

public sealed record OrderPlacedMessage(
    Guid MessageId,
    int OrderId,
    int ProductId,
    int Quantity,
    DateTime OccurredAtUtc);
