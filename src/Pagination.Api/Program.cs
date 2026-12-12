using Microsoft.EntityFrameworkCore;
using Pagination.Api.Data;
using Pagination.Api.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddDbContext<ArticlesDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Articles")
        ?? "Data Source=pagination-demo.db"));
builder.Services.AddScoped<ArticlePaginationService>();

var app = builder.Build();

// EnsureCreated yalnız öyrənmə demosu üçündür; real tətbiqdə migrations istifadə edin.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ArticlesDbContext>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Articles.AnyAsync())
    {
        var publishedAt = DateTime.UtcNow;
        db.Articles.AddRange(Enumerable.Range(1, 250).Select(index => new Article
        {
            Title = $"Demo məqalə {index}",
            Summary = $"Pagination nümunəsi üçün məqalə {index}.",
            PublishedAtUtc = publishedAt.AddMinutes(-index / 3)
        }));
        await db.SaveChangesAsync();
    }
}

app.MapControllers();
app.Run();
