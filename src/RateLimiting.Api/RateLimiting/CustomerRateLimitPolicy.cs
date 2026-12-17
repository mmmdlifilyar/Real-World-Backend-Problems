using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace RateLimiting.Api.RateLimiting;

public static class CustomerRateLimitPolicy
{
    public const string Name = "per-customer";
    public const int RequestsPerWindow = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static RateLimitPartition<string> Create(HttpContext context) =>
        Create(context, RequestsPerWindow, Window);

    public static RateLimitPartition<string> Create(HttpContext context, int permitLimit, TimeSpan window)
    {
        var customerId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var partitionKey = string.IsNullOrWhiteSpace(customerId) ? "unauthenticated" : customerId;

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }
}
