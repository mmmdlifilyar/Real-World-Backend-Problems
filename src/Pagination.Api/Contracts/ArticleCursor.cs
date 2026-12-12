namespace Pagination.Api.Contracts;

public sealed record ArticleCursor(DateTime PublishedAtUtc, int Id);
