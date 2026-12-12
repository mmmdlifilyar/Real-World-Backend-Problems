using Microsoft.AspNetCore.Mvc;
using Pagination.Api.Contracts;
using Pagination.Api.Services;

namespace Pagination.Api.Controllers;

[ApiController]
[Route("api/articles")]
public sealed class ArticlesController(ArticlePaginationService paginationService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResponse<ArticleListItemDto>>> GetPage(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1)
            return BadRequest("page ən azı 1 olmalıdır.");
        if (pageSize is < 1 or > 100)
            return BadRequest("pageSize 1 ilə 100 arasında olmalıdır.");

        var offset = (long)(page - 1) * pageSize;
        if (offset > int.MaxValue)
            return BadRequest("Bu page dəyəri çox böyükdür; cursor endpoint-indən istifadə edin.");

        var result = await paginationService.GetOffsetPageAsync(page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("feed")]
    public async Task<ActionResult<CursorPageResponse<ArticleListItemDto>>> GetFeed(
        [FromQuery] DateTime? afterPublishedAtUtc = null,
        [FromQuery] int? afterId = null,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (pageSize is < 1 or > 100)
            return BadRequest("pageSize 1 ilə 100 arasında olmalıdır.");
        if (afterPublishedAtUtc.HasValue != afterId.HasValue)
            return BadRequest("Cursor üçün afterPublishedAtUtc və afterId birlikdə verilməlidir.");
        if (afterId is <= 0)
            return BadRequest("afterId müsbət olmalıdır.");

        ArticleCursor? cursor = afterPublishedAtUtc is not null
            ? new ArticleCursor(afterPublishedAtUtc.Value, afterId!.Value)
            : null;

        var result = await paginationService.GetAfterAsync(cursor, pageSize, cancellationToken);
        return Ok(result);
    }
}
