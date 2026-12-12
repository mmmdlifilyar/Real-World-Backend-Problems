using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pagination.Api.Contracts;
using Pagination.Api.Data;
using Pagination.Api.Services;
using Xunit;

namespace Pagination.Tests;

public sealed class ArticlePaginationTests
{
    [Fact]
    public async Task Offset_pages_are_stably_ordered_and_do_not_overlap()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = new ArticlesDbContext(fixture.Options);
        var service = new ArticlePaginationService(db);

        var first = await service.GetOffsetPageAsync(1, 2, CancellationToken.None);
        var second = await service.GetOffsetPageAsync(2, 2, CancellationToken.None);

        Assert.Equal(5, first.TotalCount);
        Assert.Equal(3, first.Items[0].Id); // Eyni tarixdə ID ikinci sıralama açarıdır.
        Assert.True(first.HasNextPage);
        Assert.Equal(2, second.Items.Count);
        Assert.Empty(first.Items.Select(x => x.Id).Intersect(second.Items.Select(x => x.Id)));
    }

    [Fact]
    public async Task Keyset_cursor_continues_after_the_last_item_including_ties()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = new ArticlesDbContext(fixture.Options);
        var service = new ArticlePaginationService(db);

        var first = await service.GetAfterAsync(null, 2, CancellationToken.None);
        var second = await service.GetAfterAsync(first.NextCursor, 2, CancellationToken.None);

        Assert.True(first.HasMore);
        Assert.NotNull(first.NextCursor);
        Assert.Equal(new[] { 3, 2 }, first.Items.Select(x => x.Id));
        Assert.Equal(new[] { 1, 4 }, second.Items.Select(x => x.Id));
        Assert.Empty(first.Items.Select(x => x.Id).Intersect(second.Items.Select(x => x.Id)));
        Assert.True(second.HasMore);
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
            var options = new DbContextOptionsBuilder<ArticlesDbContext>().UseSqlite(connection).Options;
            await using var db = new ArticlesDbContext(options);
            await db.Database.EnsureCreatedAsync();
            var sameDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            db.Articles.AddRange(
                new Article { Title = "One", Summary = "Summary", PublishedAtUtc = sameDate.AddDays(-1) },
                new Article { Title = "Two", Summary = "Summary", PublishedAtUtc = sameDate },
                new Article { Title = "Three", Summary = "Summary", PublishedAtUtc = sameDate },
                new Article { Title = "Four", Summary = "Summary", PublishedAtUtc = sameDate.AddDays(-2) },
                new Article { Title = "Five", Summary = "Summary", PublishedAtUtc = sameDate.AddDays(-3) });
            await db.SaveChangesAsync();
            return new Fixture(connection, options);
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
