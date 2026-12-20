using Microsoft.EntityFrameworkCore;

namespace BackgroundJobs.Api;

public sealed class Order
{
    public int Id { get; set; }
    public decimal Total { get; set; }
    public bool InvoiceCreated { get; set; }
}

public sealed class Invoice
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public decimal Amount { get; set; }
}

public sealed class JobsDbContext(DbContextOptions<JobsDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Invoice> Invoices => Set<Invoice>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Invoice>().HasIndex(x => x.OrderId).IsUnique();
        modelBuilder.Entity<Invoice>().HasOne<Order>().WithMany()
            .HasForeignKey(x => x.OrderId);
    }
}

public sealed class InvoiceProcessor(JobsDbContext db)
{
    public async Task ProcessPendingAsync(CancellationToken ct = default)
    {
        var ids = await db.Orders.AsNoTracking().Where(x => !x.InvoiceCreated)
            .OrderBy(x => x.Id).Select(x => x.Id).Take(100).ToListAsync(ct);
        foreach (var id in ids)
            await ProcessAsync(id, ct);
    }

    public async Task ProcessAsync(int orderId, CancellationToken ct = default)
    {
        var order = await db.Orders.SingleOrDefaultAsync(x => x.Id == orderId, ct);
        if (order is null || order.InvoiceCreated) return;

        // One SaveChanges persists the invoice and completion flag together.
        // A competing worker can win the unique index race. The next poll retries.
        db.Invoices.Add(new Invoice { OrderId = order.Id, Amount = order.Total });
        order.InvoiceCreated = true;
        await db.SaveChangesAsync(ct);
    }
}

public sealed class InvoiceWorker(IServiceScopeFactory scopes, ILogger<InvoiceWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<InvoiceProcessor>().ProcessPendingAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Invoice batch failed; retrying on next poll"); }

            try { if (!await timer.WaitForNextTickAsync(ct)) break; }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
        }
    }
}
