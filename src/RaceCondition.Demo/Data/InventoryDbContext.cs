using Microsoft.EntityFrameworkCore;
using RaceCondition.Demo.Models;

namespace RaceCondition.Demo.Data;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().ToTable(table => table.HasCheckConstraint("CK_Products_Stock_NonNegative", "Stock >= 0"));
        modelBuilder.Entity<Product>().Property(product => product.Name).HasMaxLength(200).IsRequired();
    }
}
