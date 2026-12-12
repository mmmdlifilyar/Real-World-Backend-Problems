using Idempotency.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Idempotency.Api.Data;

public sealed class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var payment = modelBuilder.Entity<Payment>();
        payment.HasIndex(x => new { x.CustomerId, x.IdempotencyKey }).IsUnique();
        payment.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        payment.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        payment.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
        payment.Property(x => x.Amount).HasPrecision(18, 2);
        payment.ToTable(table => table.HasCheckConstraint("CK_Payments_Amount_Positive", "Amount > 0"));
    }
}
