using Concurrency.Api.Contracts;
using Concurrency.Api.Data;
using Concurrency.Api.Models;
using Concurrency.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Concurrency.Tests;

public sealed class ConcurrencyTests
{
    [Fact]
    public async Task Successful_update_increments_the_version()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = new ArticlesDbContext(fixture.Options);
        var service = new ArticleService(db);

        var result = await service.UpdateAsync(
            1,
            new UpdateArticleRequest { Title = "Updated", Version = 1 },
            CancellationToken.None);

        Assert.Equal(UpdateArticleStatus.Updated, result.Status);
        Assert.Equal("Updated", result.Article!.Title);
        Assert.Equal(2, result.Article.Version);
    }

    [Fact]
    public async Task Stale_request_returns_conflict_without_overwriting_newer_data()
    {
        await using var fixture = await Fixture.CreateAsync();

        await using (var firstEditor = new ArticlesDbContext(fixture.Options))
        {
            var result = await new ArticleService(firstEditor).UpdateAsync(
                1,
                new UpdateArticleRequest { Title = "First editor", Version = 1 },
                CancellationToken.None);
            Assert.Equal(UpdateArticleStatus.Updated, result.Status);
        }

        await using (var staleEditor = new ArticlesDbContext(fixture.Options))
        {
            var result = await new ArticleService(staleEditor).UpdateAsync(
                1,
                new UpdateArticleRequest { Title = "Stale editor", Version = 1 },
                CancellationToken.None);

            Assert.Equal(UpdateArticleStatus.Conflict, result.Status);
            Assert.Equal(2, result.CurrentVersion);
        }

        await using var verification = new ArticlesDbContext(fixture.Options);
        var stored = await verification.Articles.SingleAsync(x => x.Id == 1);
        Assert.Equal("First editor", stored.Title);
        Assert.Equal(2, stored.Version);
    }

    [Fact]
    public async Task Ef_core_detects_a_race_after_both_contexts_read_the_same_version()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var contextA = new ArticlesDbContext(fixture.Options);
        await using var contextB = new ArticlesDbContext(fixture.Options);

        var articleA = await contextA.Articles.SingleAsync(x => x.Id == 1);
        var articleB = await contextB.Articles.SingleAsync(x => x.Id == 1);
        Assert.Equal(articleA.Version, articleB.Version);

        articleA.Title = "Saved first";
        articleA.Version++;
        await contextA.SaveChangesAsync();

        articleB.Title = "Must be rejected";
        articleB.Version++;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => contextB.SaveChangesAsync());

        await using var verification = new ArticlesDbContext(fixture.Options);
        var stored = await verification.Articles.SingleAsync(x => x.Id == 1);
        Assert.Equal("Saved first", stored.Title);
        Assert.Equal(2, stored.Version);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public DbContextOptions<ArticlesDbContext> Options { get; }

        private Fixture(SqliteConnection connection, DbContextOptions<ArticlesDbContext> options)
        {
            _connection = connection;
            Options = options;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<ArticlesDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var db = new ArticlesDbContext(options);
            await db.Database.EnsureCreatedAsync();
            db.Articles.Add(new Article { Id = 1, Title = "Original", Version = 1 });
            await db.SaveChangesAsync();

            return new Fixture(connection, options);
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
