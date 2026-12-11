namespace NPlusOne.Demo.Models;

public sealed record OrderSummaryDto(int OrderId, DateTime CreatedAt, string CustomerName, decimal Total);

