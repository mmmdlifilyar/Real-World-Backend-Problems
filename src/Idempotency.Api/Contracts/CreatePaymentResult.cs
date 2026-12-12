namespace Idempotency.Api.Contracts;

public sealed record CreatePaymentResult(
    int StatusCode,
    PaymentResponse? Payment,
    string? Error = null);
