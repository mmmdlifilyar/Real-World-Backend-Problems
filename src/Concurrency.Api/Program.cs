using Concurrency.Api.Data;
using Concurrency.Api.Models;
using Concurrency.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddDbContext<ArticlesDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Articles")
        ?? "Data Source=concurrency-demo.db"));
builder.Services.AddScoped<ArticleService>();

var app = builder.Build();

// EnsureCreated yalnız bu öyrənmə nümunəsini lokalda rahat başlatmaq üçündür.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ArticlesDbContext>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Articles.AnyAsync())
    {
        db.Articles.Add(new Article { Title = "Concurrency demo məqaləsi" });
        await db.SaveChangesAsync();
    }
}

app.MapControllers();
app.Run();

public partial class Program;
