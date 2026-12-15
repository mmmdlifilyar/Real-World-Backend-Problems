namespace Outbox.Api.Contracts;

public sealed record OrderResponse(int OrderId, int ProductId, int Quantity, DateTime CreatedAtUtc);
