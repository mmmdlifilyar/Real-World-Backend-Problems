using Xunit;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using RateLimiting.Api.RateLimiting;

namespace RateLimiting.Tests;

public sealed class CustomerRateLimitPolicyTests
{
    [Fact]
    public async Task EnforcesLimitForOneCustomer_AndKeepsOtherCustomersIndependent()
    {
        using var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            CustomerRateLimitPolicy.Create(context, permitLimit: 2, window: TimeSpan.FromMinutes(1)));

        var customerA = CreateContext("customer-a");
        var customerB = CreateContext("customer-b");

        using var firstA = await limiter.AcquireAsync(customerA);
        using var secondA = await limiter.AcquireAsync(customerA);
        using var rejectedA = await limiter.AcquireAsync(customerA);
        using var firstB = await limiter.AcquireAsync(customerB);

        Assert.True(firstA.IsAcquired);
        Assert.True(secondA.IsAcquired);
        Assert.False(rejectedA.IsAcquired);
        Assert.True(firstB.IsAcquired);
    }

    [Fact]
    public async Task UsesValidatedIdentityClaim_AsPartitionKey()
    {
        using var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            CustomerRateLimitPolicy.Create(context, permitLimit: 1, window: TimeSpan.FromMinutes(1)));

        using var first = await limiter.AcquireAsync(CreateContext("customer-a"));
        using var sameCustomerFromAnotherRequest = await limiter.AcquireAsync(CreateContext("customer-a"));
        using var otherCustomer = await limiter.AcquireAsync(CreateContext("customer-b"));

        Assert.True(first.IsAcquired);
        Assert.False(sameCustomerFromAnotherRequest.IsAcquired);
        Assert.True(otherCustomer.IsAcquired);
    }

    private static HttpContext CreateContext(string customerId)
    {
        var context = new DefaultHttpContext();
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, customerId)],
            authenticationType: "test");
        context.User = new ClaimsPrincipal(identity);
        return context;
    }
}


