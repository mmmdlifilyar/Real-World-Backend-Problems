using Microsoft.EntityFrameworkCore;
using Outbox.Api.Data;
using Outbox.Api.Models;
using Outbox.Api.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddDbContextFactory<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Orders")
        ?? "Data Source=outbox-demo.db"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IMessagePublisher, DemoMessagePublisher>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<OutboxProcessor>();
builder.Services.AddHostedService<OutboxWorker>();

var app = builder.Build();

// EnsureCreated istifadə olunur ki, nümunə lokalda dərhal işləsin.
await using (var scope = app.Services.CreateAsyncScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.EnsureCreatedAsync();
}

app.MapControllers();
app.Run();

public partial class Program;
