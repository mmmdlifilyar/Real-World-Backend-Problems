using System.ComponentModel.DataAnnotations;

namespace Concurrency.Api.Contracts;

public sealed class UpdateArticleRequest
{
    [Required, StringLength(200, MinimumLength = 1)]
    public required string Title { get; init; }

    [Range(1, int.MaxValue)]
    public int Version { get; init; }
}
