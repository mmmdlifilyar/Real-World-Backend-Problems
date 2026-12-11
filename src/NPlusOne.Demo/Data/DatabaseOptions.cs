using Microsoft.EntityFrameworkCore;

namespace NPlusOne.Demo.Data;

public static class DatabaseOptions
{
    public static DbContextOptions<AppDbContext> Create(string? sqlServerConnectionString = null)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        if (string.IsNullOrWhiteSpace(sqlServerConnectionString))
            builder.UseSqlite("Data Source=nplusone-demo.db");
        else
            builder.UseSqlServer(sqlServerConnectionString);
        return builder.Options;
    }
}

