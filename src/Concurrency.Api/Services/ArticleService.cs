using Concurrency.Api.Contracts;
using Concurrency.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Concurrency.Api.Services;

public sealed class ArticleService(ArticlesDbContext db)
{
    public async Task<ArticleResponse?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken)
    {
        return await db.Articles.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new ArticleResponse(x.Id, x.Title, x.Version))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<UpdateArticleResult> UpdateAsync(
        int id,
        UpdateArticleRequest request,
        CancellationToken cancellationToken)
    {
        var article = await db.Articles
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (article is null)
            return new(UpdateArticleStatus.NotFound);

        // Köhnə versiya ilə gələn sorğunu yazmadan conflict qaytarırıq.
        if (article.Version != request.Version)
        {
            return new(
                UpdateArticleStatus.Conflict,
                CurrentVersion: article.Version);
        }

        article.Title = request.Title.Trim();
        article.Version++;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new(
                UpdateArticleStatus.Updated,
                new ArticleResponse(article.Id, article.Title, article.Version));
        }
        catch (DbUpdateConcurrencyException)
        {
            // İlkin versiya yoxlamasından sonra başqa sorğu yazmış ola bilər.
            var currentVersion = await db.Articles.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => (int?)x.Version)
                .SingleOrDefaultAsync(cancellationToken);

            if (currentVersion is null)
                return new(UpdateArticleStatus.NotFound);

            return new(
                UpdateArticleStatus.Conflict,
                CurrentVersion: currentVersion);
        }
    }
}
