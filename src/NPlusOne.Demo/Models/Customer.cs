namespace NPlusOne.Demo.Models;

public sealed class Customer
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}

