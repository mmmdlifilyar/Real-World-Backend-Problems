using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace RateLimiting.Api.Authentication;

public sealed class DemoApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IConfiguration _configuration;

    public DemoApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IConfiguration configuration)
        : base(options, logger, encoder)
    {
        _configuration = configuration;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Demo-Api-Key", out var keyValues))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var key = keyValues.ToString();
        var customerId = _configuration[$"RateLimitDemo:Clients:{key}"];
        if (string.IsNullOrWhiteSpace(customerId))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid demo API key."));
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, customerId),
            new Claim(ClaimTypes.Name, customerId)
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
