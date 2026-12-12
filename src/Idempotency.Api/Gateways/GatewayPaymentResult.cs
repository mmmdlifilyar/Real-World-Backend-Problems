namespace Idempotency.Api.Gateways;

public sealed record GatewayPaymentResult(bool Succeeded, string? TransactionId);
