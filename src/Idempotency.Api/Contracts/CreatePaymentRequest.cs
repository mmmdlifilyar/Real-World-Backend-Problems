using System.ComponentModel.DataAnnotations;

namespace Idempotency.Api.Contracts;

public sealed class CreatePaymentRequest
{
    [Range(1, int.MaxValue)]
    public int CustomerId { get; init; }

    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Amount { get; init; }

    [Required, StringLength(3, MinimumLength = 3)]
    public required string Currency { get; init; }
}
