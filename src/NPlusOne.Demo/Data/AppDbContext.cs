using Microsoft.EntityFrameworkCore;
using NPlusOne.Demo.Models;

namespace NPlusOne.Demo.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>().Property(x => x.FullName).HasMaxLength(200).IsRequired();
        modelBuilder.Entity<Order>().HasOne(x => x.Customer).WithMany(x => x.Orders)
            .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OrderItem>().Property(x => x.ProductName).HasMaxLength(200).IsRequired();
        modelBuilder.Entity<OrderItem>().Property(x => x.Price).HasPrecision(18, 2);
        modelBuilder.Entity<OrderItem>().HasOne(x => x.Order).WithMany(x => x.OrderItems)
            .HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

