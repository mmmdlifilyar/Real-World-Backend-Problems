using Concurrency.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Concurrency.Api.Data;

public sealed class ArticlesDbContext(DbContextOptions<ArticlesDbContext> options)
    : DbContext(options)
{
    public DbSet<Article> Articles => Set<Article>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Article>().Property(x => x.Title)
            .HasMaxLength(200).IsRequired();
        modelBuilder.Entity<Article>().Property(x => x.Version)
            .IsConcurrencyToken();
    }
}
