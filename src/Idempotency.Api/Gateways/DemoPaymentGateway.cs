using System.Collections.Concurrent;

namespace Idempotency.Api.Gateways;

// Yalnız lokal demo üçündür. Real payment provider adapter-i ilə əvəz edilməlidir.
public sealed class DemoPaymentGateway : IPaymentGateway
{
    private readonly ConcurrentDictionary<string, GatewayPaymentResult> _results = new();

    public Task<GatewayPaymentResult> ChargeAsync(
        int customerId,
        decimal amount,
        string currency,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var providerKey = $"{customerId}:{idempotencyKey}";
        var result = _results.GetOrAdd(providerKey, _ =>
            new GatewayPaymentResult(true, $"demo-{Guid.NewGuid():N}"));
        return Task.FromResult(result);
    }
}
