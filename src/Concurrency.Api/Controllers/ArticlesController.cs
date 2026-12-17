using Concurrency.Api.Contracts;
using Concurrency.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Concurrency.Api.Controllers;

[ApiController]
[Route("api/articles")]
public sealed class ArticlesController(ArticleService articleService) : ControllerBase
{
    [HttpGet("{id:int}")]
    [ProducesResponseType<ArticleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ArticleResponse>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var article = await articleService.GetByIdAsync(id, cancellationToken);
        return article is null ? NotFound() : Ok(article);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<ArticleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ArticleResponse>> Update(
        int id,
        [FromBody] UpdateArticleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await articleService.UpdateAsync(id, request, cancellationToken);

        if (result.Status == UpdateArticleStatus.NotFound)
            return NotFound();

        if (result.Status == UpdateArticleStatus.Conflict)
        {
            var problem = new ProblemDetails
            {
                Title = "Məqalə başqa sorğu tərəfindən dəyişdirilib.",
                Detail = "Məlumatı yenidən oxuyun və dəyişikliklərinizi təkrar tətbiq edin.",
                Status = StatusCodes.Status409Conflict
            };
            problem.Extensions["currentVersion"] = result.CurrentVersion;
            return Conflict(problem);
        }

        return Ok(result.Article);
    }
}
