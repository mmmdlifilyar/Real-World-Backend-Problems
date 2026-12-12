namespace Pagination.Api.Contracts;

public sealed record PageResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    long TotalCount,
    bool HasNextPage);
