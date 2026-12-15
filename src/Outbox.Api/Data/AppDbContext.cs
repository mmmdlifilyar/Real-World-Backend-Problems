using Microsoft.EntityFrameworkCore;
using Outbox.Api.Models;

namespace Outbox.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<NotificationReceipt> NotificationReceipts => Set<NotificationReceipt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>().Property(x => x.Type).HasMaxLength(200).IsRequired();
        modelBuilder.Entity<OutboxMessage>().Property(x => x.Payload).IsRequired();
        modelBuilder.Entity<OutboxMessage>()
            .HasIndex(x => new { x.ProcessedAtUtc, x.NextAttemptAtUtc, x.CreatedAtUtc });

        modelBuilder.Entity<InboxMessage>().HasKey(x => x.MessageId);
        modelBuilder.Entity<NotificationReceipt>().HasKey(x => x.MessageId);
    }
}
