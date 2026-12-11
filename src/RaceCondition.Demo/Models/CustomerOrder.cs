namespace RaceCondition.Demo.Models;

public sealed class CustomerOrder
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
