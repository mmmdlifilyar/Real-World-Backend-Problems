using Idempotency.Api.Contracts;
using Idempotency.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Idempotency.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class PaymentsController(PaymentService paymentService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status402PaymentRequired)]
    public async Task<IActionResult> Create(
        [FromBody] CreatePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await paymentService.CreateAsync(request, idempotencyKey, cancellationToken);
        if (result.Error is not null)
            return Problem(title: result.Error, statusCode: result.StatusCode);

        return StatusCode(result.StatusCode, result.Payment);
    }
}
