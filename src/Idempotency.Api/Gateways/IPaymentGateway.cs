namespace Idempotency.Api.Gateways;

public interface IPaymentGateway
{
    // Gateway eyni customer və key üçün təkrar çağırışları özü də idempotent emal etməlidir.
    Task<GatewayPaymentResult> ChargeAsync(
        int customerId,
        decimal amount,
        string currency,
        string idempotencyKey,
        CancellationToken cancellationToken);
}
