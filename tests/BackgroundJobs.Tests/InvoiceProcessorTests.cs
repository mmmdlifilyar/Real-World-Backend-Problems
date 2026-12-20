using BackgroundJobs.Api;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BackgroundJobs.Tests;

public sealed class InvoiceProcessorTests
{
    [Fact]
    public async Task RepeatedProcessing_CreatesOneInvoice()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<JobsDbContext>().UseSqlite(connection).Options;
        await using (var db = new JobsDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            db.Orders.Add(new Order { Id = 42, Total = 150m });
            await db.SaveChangesAsync();
            await new InvoiceProcessor(db).ProcessAsync(42);
        }
        await using (var restarted = new JobsDbContext(options))
        {
            await new InvoiceProcessor(restarted).ProcessPendingAsync();
            await new InvoiceProcessor(restarted).ProcessAsync(42);
            Assert.Equal(150m, (await restarted.Invoices.SingleAsync()).Amount);
            Assert.True((await restarted.Orders.SingleAsync()).InvoiceCreated);
        }
    }

    [Fact]
    public async Task UniqueOrderIndex_RejectsDuplicateInvoice()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<JobsDbContext>().UseSqlite(connection).Options;
        await using var db = new JobsDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Orders.Add(new Order { Id = 42, Total = 150m });
        await db.SaveChangesAsync();
        db.Invoices.Add(new Invoice { OrderId = 42, Amount = 150m });
        await db.SaveChangesAsync();
        db.Invoices.Add(new Invoice { OrderId = 42, Amount = 150m });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
