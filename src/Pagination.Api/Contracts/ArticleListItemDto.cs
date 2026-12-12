namespace Pagination.Api.Contracts;

public sealed record ArticleListItemDto(
    int Id,
    string Title,
    string Summary,
    DateTime PublishedAtUtc);
