using Concurrency.Api.Contracts;

namespace Concurrency.Api.Services;

public enum UpdateArticleStatus
{
    Updated,
    NotFound,
    Conflict
}

public sealed record UpdateArticleResult(
    UpdateArticleStatus Status,
    ArticleResponse? Article = null,
    int? CurrentVersion = null);
