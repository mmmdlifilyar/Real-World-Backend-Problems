using Idempotency.Api.Contracts;
using Idempotency.Api.Data;
using Idempotency.Api.Gateways;
using Idempotency.Api.Models;
using Idempotency.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Idempotency.Tests;

public sealed class PaymentServiceTests
{
    [Fact]
    public async Task Repeated_key_returns_original_payment_without_second_charge()
    {
        await using var fixture = await Fixture.CreateAsync();
        var gateway = new CountingGateway();
        var service = new PaymentService(fixture.Factory, gateway);
        var request = new CreatePaymentRequest { CustomerId = 7, Amount = 12.50m, Currency = "AZN" };

        var first = await service.CreateAsync(request, "key-001", CancellationToken.None);
        var replay = await service.CreateAsync(request, "key-001", CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, first.StatusCode);
        Assert.Equal(first.Payment, replay.Payment);
        Assert.Equal(1, gateway.CallCount);
        Assert.Equal(1, await fixture.CountPaymentsAsync());
    }

    [Fact]
    public async Task Same_key_with_different_request_returns_conflict()
    {
        await using var fixture = await Fixture.CreateAsync();
        var gateway = new CountingGateway();
        var service = new PaymentService(fixture.Factory, gateway);

        await service.CreateAsync(
            new CreatePaymentRequest { CustomerId = 7, Amount = 12.50m, Currency = "AZN" },
            "key-002", CancellationToken.None);

        var conflict = await service.CreateAsync(
            new CreatePaymentRequest { CustomerId = 7, Amount = 99m, Currency = "AZN" },
            "key-002", CancellationToken.None);

        Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);
        Assert.Equal(1, gateway.CallCount);
        Assert.Equal(1, await fixture.CountPaymentsAsync());
    }

    [Fact]
    public async Task Pending_payment_retries_gateway_with_same_key()
    {
        await using var fixture = await Fixture.CreateAsync();
        var gateway = new CountingGateway { FailFirstCall = true };
        var service = new PaymentService(fixture.Factory, gateway);
        var request = new CreatePaymentRequest { CustomerId = 7, Amount = 12.50m, Currency = "AZN" };

        var pending = await service.CreateAsync(request, "key-003", CancellationToken.None);
        var completed = await service.CreateAsync(request, "key-003", CancellationToken.None);

        Assert.Equal(StatusCodes.Status202Accepted, pending.StatusCode);
        Assert.Equal(PaymentStatus.Succeeded, completed.Payment!.Status);
        Assert.Equal(2, gateway.CallCount);
        Assert.Equal(1, await fixture.CountPaymentsAsync());
    }

    private sealed class CountingGateway : IPaymentGateway
    {
        private int _callCount;
        public int CallCount => _callCount;
        public bool FailFirstCall { get; init; }

        public Task<GatewayPaymentResult> ChargeAsync(
            int customerId, decimal amount, string currency,
            string idempotencyKey, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _callCount);
            if (FailFirstCall && call == 1)
                throw new TimeoutException("Simulated gateway timeout.");

            return Task.FromResult(new GatewayPaymentResult(true, $"test-{customerId}-{idempotencyKey}"));
        }
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        public IDbContextFactory<PaymentsDbContext> Factory { get; }

        private Fixture(SqliteConnection connection, IDbContextFactory<PaymentsDbContext> factory)
        {
            _connection = connection;
            Factory = factory;
        }

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<PaymentsDbContext>().UseSqlite(connection).Options;
            var factory = new TestDbContextFactory(options);
            await using var db = factory.CreateDbContext();
            await db.Database.EnsureCreatedAsync();
            return new Fixture(connection, factory);
        }

        public async Task<int> CountPaymentsAsync()
        {
            await using var db = await Factory.CreateDbContextAsync();
            return await db.Payments.CountAsync();
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }

    private sealed class TestDbContextFactory(DbContextOptions<PaymentsDbContext> options)
        : IDbContextFactory<PaymentsDbContext>
    {
        public PaymentsDbContext CreateDbContext() => new(options);
        public Task<PaymentsDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
