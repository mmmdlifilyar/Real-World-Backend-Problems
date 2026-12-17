using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RateLimiting.Api.RateLimiting;

namespace RateLimiting.Api.Controllers;

[ApiController]
[Route("api/rate-limit")]
[Authorize]
[EnableRateLimiting(CustomerRateLimitPolicy.Name)]
public sealed class RateLimitController : ControllerBase
{
    [HttpGet("check")]
    public IActionResult Check() => Ok(new
    {
        customerId = User.Identity?.Name,
        message = "Request accepted.",
        limit = CustomerRateLimitPolicy.RequestsPerWindow,
        windowSeconds = (int)CustomerRateLimitPolicy.Window.TotalSeconds
    });
}
