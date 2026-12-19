using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace CacheInvalidation.Api;

public sealed class CacheInvalidationProcessor(
    ProductsDbContext db, IDistributedCache cache, ILogger<CacheInvalidationProcessor> logger)
{
    public async Task ProcessAsync(CancellationToken ct = default)
    {
        var messages = await db.CacheInvalidationMessages
            .Where(m => m.ProcessedAtUtc == null)
            .OrderBy(m => m.CreatedAtUtc).ThenBy(m => m.Id)
            .Take(100).ToListAsync(ct);

        foreach (var message in messages)
        {
            try
            {
                await cache.RemoveAsync(message.CacheKey, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not invalidate cache for message {MessageId}", message.Id);
                continue;
            }

            message.ProcessedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }
}

public sealed class CacheInvalidationWorker(IServiceScopeFactory scopes, ILogger<CacheInvalidationWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<CacheInvalidationProcessor>().ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Cache invalidation batch failed"); }

            try { if (!await timer.WaitForNextTickAsync(stoppingToken)) break; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
