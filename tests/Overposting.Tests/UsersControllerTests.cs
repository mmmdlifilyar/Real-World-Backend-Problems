using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Overposting.Api.Contracts;
using Overposting.Api.Controllers;
using Overposting.Api.Data;
using Xunit;

namespace Overposting.Tests;

public sealed class UsersControllerTests
{
    [Fact]
    public async Task Profile_update_changes_allowed_field_but_preserves_privileged_and_server_fields()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = new UsersDbContext(fixture.Options);
        var before = await db.Users.SingleAsync(x => x.Id == 1);
        var createdAt = before.CreatedAtUtc;
        var controller = new UsersController(db);

        var result = await controller.UpdateProfile(1, new UpdateProfileRequest { DisplayName = "  Leyla  " }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<UserProfileResponse>(ok.Value);
        Assert.Equal("Leyla", response.DisplayName);
        Assert.Equal("user@example.com", response.Email);
        Assert.False(response.IsAdmin);

        var stored = await db.Users.AsNoTracking().SingleAsync(x => x.Id == 1);
        Assert.Equal("Leyla", stored.DisplayName);
        Assert.Equal("user@example.com", stored.Email);
        Assert.False(stored.IsAdmin);
        Assert.Equal(createdAt, stored.CreatedAtUtc);
    }

    [Fact]
    public async Task Update_returns_not_found_for_unknown_user()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = new UsersDbContext(fixture.Options);
        var controller = new UsersController(db);

        var result = await controller.UpdateProfile(999, new UpdateProfileRequest { DisplayName = "Someone" }, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Request_dto_does_not_expose_sensitive_entity_properties()
    {
        var properties = typeof(UpdateProfileRequest).GetProperties().Select(x => x.Name);

        Assert.Equal(new[] { "DisplayName" }, properties);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public DbContextOptions<UsersDbContext> Options { get; }

        private Fixture(SqliteConnection connection, DbContextOptions<UsersDbContext> options)
        {
            _connection = connection;
            Options = options;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<UsersDbContext>().UseSqlite(connection).Options;
            await using var db = new UsersDbContext(options);
            await db.Database.EnsureCreatedAsync();
            db.Users.Add(new User
            {
                Id = 1,
                DisplayName = "Original",
                Email = "user@example.com",
                IsAdmin = false,
                CreatedAtUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            });
            await db.SaveChangesAsync();
            return new Fixture(connection, options);
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
