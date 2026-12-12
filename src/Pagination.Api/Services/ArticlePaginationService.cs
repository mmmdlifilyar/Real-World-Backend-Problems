using Microsoft.EntityFrameworkCore;
using Pagination.Api.Contracts;
using Pagination.Api.Data;

namespace Pagination.Api.Services;

public sealed class ArticlePaginationService(ArticlesDbContext db)
{
    public async Task<PageResponse<ArticleListItemDto>> GetOffsetPageAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Articles.AsNoTracking();
        var totalCount = await query.LongCountAsync(cancellationToken);
        var offset = (long)(page - 1) * pageSize;

        var rows = await query
            .OrderByDescending(article => article.PublishedAtUtc)
            .ThenByDescending(article => article.Id)
            .Select(article => new ArticleListItemDto(
                article.Id, article.Title, article.Summary, article.PublishedAtUtc))
            .Skip((int)offset)
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        var hasNextPage = rows.Count > pageSize;
        var items = rows.Take(pageSize).ToList();
        return new PageResponse<ArticleListItemDto>(items, page, pageSize, totalCount, hasNextPage);
    }

    public async Task<CursorPageResponse<ArticleListItemDto>> GetAfterAsync(
        ArticleCursor? cursor,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Articles.AsNoTracking();

        if (cursor is not null)
        {
            query = query.Where(article =>
                article.PublishedAtUtc < cursor.PublishedAtUtc ||
                (article.PublishedAtUtc == cursor.PublishedAtUtc && article.Id < cursor.Id));
        }

        var rows = await query
            .OrderByDescending(article => article.PublishedAtUtc)
            .ThenByDescending(article => article.Id)
            .Select(article => new ArticleListItemDto(
                article.Id, article.Title, article.Summary, article.PublishedAtUtc))
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var items = rows.Take(pageSize).ToList();
        var lastItem = items.LastOrDefault();
        var nextCursor = hasMore && lastItem is not null
            ? new ArticleCursor(lastItem.PublishedAtUtc, lastItem.Id)
            : null;

        return new CursorPageResponse<ArticleListItemDto>(items, hasMore, nextCursor);
    }
}
