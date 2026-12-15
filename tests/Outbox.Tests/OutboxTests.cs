using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Outbox.Api.Contracts;
using Outbox.Api.Data;
using Outbox.Api.Models;
using Outbox.Api.Services;
using Xunit;

namespace Outbox.Tests;

public sealed class OutboxTests
{
    [Fact]
    public async Task Creating_order_persists_order_and_outbox_message_together()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using var db = new AppDbContext(fixture.Options);
        var service = new OrderService(db);

        var order = await service.CreateAsync(
            new CreateOrderRequest { ProductId = 7, Quantity = 2 }, CancellationToken.None);

        Assert.Equal(1, await db.Orders.CountAsync());
        var outbox = await db.OutboxMessages.SingleAsync();
        Assert.Equal(nameof(OrderPlacedMessage), outbox.Type);
        var payload = System.Text.Json.JsonSerializer.Deserialize<OrderPlacedMessage>(outbox.Payload)!;
        Assert.Equal(order.OrderId, payload.OrderId);
        Assert.Equal(outbox.Id, payload.MessageId);
        Assert.Null(outbox.ProcessedAtUtc);
    }

    [Fact]
    public async Task Failed_publish_remains_pending_and_is_retried_after_a_new_scope()
    {
        await using var fixture = await Fixture.CreateAsync();
        int orderId;
        await using (var db = new AppDbContext(fixture.Options))
        {
            var order = await new OrderService(db).CreateAsync(
                new CreateOrderRequest { ProductId = 4, Quantity = 1 }, CancellationToken.None);
            orderId = order.OrderId;
        }

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var publisher = new FailOncePublisher();

        await using (var firstScopeDb = new AppDbContext(fixture.Options))
        {
            var processor = CreateProcessor(firstScopeDb, publisher, clock);
            Assert.Equal(1, await processor.ProcessPendingAsync(CancellationToken.None));
            var pending = await firstScopeDb.OutboxMessages.SingleAsync();
            Assert.Null(pending.ProcessedAtUtc);
            Assert.Equal(1, pending.Attempts);
            Assert.NotNull(pending.NextAttemptAtUtc);
        }

        clock.Advance(TimeSpan.FromSeconds(3));
        await using (var restartedScopeDb = new AppDbContext(fixture.Options))
        {
            var processor = CreateProcessor(restartedScopeDb, publisher, clock);
            Assert.Equal(1, await processor.ProcessPendingAsync(CancellationToken.None));
            var sent = await restartedScopeDb.OutboxMessages.SingleAsync();
            Assert.NotNull(sent.ProcessedAtUtc);
            Assert.Equal(2, sent.Attempts);
            Assert.Equal(orderId, publisher.LastOrderId);
        }
    }

    [Fact]
    public async Task Consumer_records_duplicate_message_only_once()
    {
        await using var fixture = await Fixture.CreateAsync();
        var messageId = Guid.NewGuid();
        var payload = System.Text.Json.JsonSerializer.Serialize(
            new OrderPlacedMessage(messageId, 15, 2, 1, DateTime.UtcNow));
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);

        await using (var firstDb = new AppDbContext(fixture.Options))
        {
            var consumer = new NotificationConsumer(firstDb, clock);
            Assert.True(await consumer.HandleAsync(messageId, payload, CancellationToken.None));
        }

        await using (var secondDb = new AppDbContext(fixture.Options))
        {
            var consumer = new NotificationConsumer(secondDb, clock);
            Assert.False(await consumer.HandleAsync(messageId, payload, CancellationToken.None));
        }

        await using var verify = new AppDbContext(fixture.Options);
        Assert.Single(await verify.InboxMessages.ToListAsync());
        Assert.Single(await verify.NotificationReceipts.ToListAsync());
    }

    private static OutboxProcessor CreateProcessor(
        AppDbContext db, IMessagePublisher publisher, TimeProvider clock) =>
        new(db, publisher, clock, NullLogger<OutboxProcessor>.Instance);

    private sealed class FailOncePublisher : IMessagePublisher
    {
        private int _calls;
        public int LastOrderId { get; private set; }

        public Task PublishAsync(Guid messageId, string messageType, string payload, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _calls) == 1)
                throw new HttpRequestException("Temporary failure");

            LastOrderId = System.Text.Json.JsonSerializer.Deserialize<OrderPlacedMessage>(payload)!.OrderId;
            return Task.CompletedTask;
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan amount) => _now = _now.Add(amount);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public DbContextOptions<AppDbContext> Options { get; }

        private Fixture(SqliteConnection connection, DbContextOptions<AppDbContext> options)
        {
            _connection = connection;
            Options = options;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
            await using var db = new AppDbContext(options);
            await db.Database.EnsureCreatedAsync();
            return new Fixture(connection, options);
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
