using Microsoft.AspNetCore.Mvc;

namespace CacheInvalidation.Api;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(ProductService service) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductResponse>> Get(int id, CancellationToken ct)
    {
        var product = await service.GetAsync(id, ct);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPut("{id:int}/price")]
    public async Task<IActionResult> UpdatePrice(int id, UpdatePriceRequest request, CancellationToken ct)
    {
        return await service.UpdatePriceAsync(id, request.Price, ct) ? NoContent() : NotFound();
    }
}
