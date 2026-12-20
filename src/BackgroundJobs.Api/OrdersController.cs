using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackgroundJobs.Api;

public sealed class CreateOrderRequest
{
    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal Total { get; init; }
}

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(JobsDbContext db) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var order = new Order { Total = request.Total };
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return AcceptedAtAction(nameof(Get), new { id = order.Id }, new { order.Id });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.Id, x.Total, x.InvoiceCreated }).SingleOrDefaultAsync(ct);
        return order is null ? NotFound() : Ok(order);
    }
}
