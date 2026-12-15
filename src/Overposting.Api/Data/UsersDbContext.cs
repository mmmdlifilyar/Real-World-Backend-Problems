using Microsoft.EntityFrameworkCore;

namespace Overposting.Api.Data;

public sealed class UsersDbContext(DbContextOptions<UsersDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
        modelBuilder.Entity<User>().Property(x => x.Email).HasMaxLength(320).IsRequired();
        modelBuilder.Entity<User>().HasIndex(x => x.Email).IsUnique();
    }
}
