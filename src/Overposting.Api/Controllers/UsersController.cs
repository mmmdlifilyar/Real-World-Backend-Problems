using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Overposting.Api.Contracts;
using Overposting.Api.Data;

namespace Overposting.Api.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(UsersDbContext db) : ControllerBase
{
    [HttpGet("{id:int}")]
    [ProducesResponseType<UserProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        return user is null ? NotFound() : Ok(ToResponse(user));
    }

    [HttpPut("{id:int}/profile")]
    [ProducesResponseType<UserProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserProfileResponse>> UpdateProfile(
        int id,
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (user is null)
            return NotFound();

        // Allow-list: entity-dən yalnız DTO-da olan, icazəli sahəni dəyişirik.
        user.DisplayName = request.DisplayName.Trim();
        await db.SaveChangesAsync(cancellationToken);

        return Ok(ToResponse(user));
    }

    private static UserProfileResponse ToResponse(User user) =>
        new(user.Id, user.DisplayName, user.Email, user.IsAdmin);
}
