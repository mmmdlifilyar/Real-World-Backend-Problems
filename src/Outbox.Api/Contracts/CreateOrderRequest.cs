using System.ComponentModel.DataAnnotations;

namespace Outbox.Api.Contracts;

public sealed class CreateOrderRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Range(1, 1000)]
    public int Quantity { get; init; }
}
