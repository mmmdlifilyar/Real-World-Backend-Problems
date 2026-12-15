using System.ComponentModel.DataAnnotations;

namespace Overposting.Api.Contracts;

// Yalnız istifadəçinin dəyişməsinə icazə verilən sahələri saxlayır.
public sealed class UpdateProfileRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public required string DisplayName { get; init; }
}
