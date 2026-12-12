using Idempotency.Api.Models;

namespace Idempotency.Api.Contracts;

public sealed record PaymentResponse(
    int PaymentId,
    PaymentStatus Status,
    string? GatewayTransactionId);
