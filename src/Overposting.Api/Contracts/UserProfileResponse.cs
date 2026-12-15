namespace Overposting.Api.Contracts;

public sealed record UserProfileResponse(int Id, string DisplayName, string Email, bool IsAdmin);
