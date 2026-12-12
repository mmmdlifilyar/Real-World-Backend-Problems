namespace Pagination.Api.Contracts;

public sealed record CursorPageResponse<T>(
    IReadOnlyList<T> Items,
    bool HasMore,
    ArticleCursor? NextCursor);
