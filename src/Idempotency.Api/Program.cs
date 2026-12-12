using Idempotency.Api.Data;
using Idempotency.Api.Gateways;
using Idempotency.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddDbContextFactory<PaymentsDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Payments")
        ?? "Data Source=idempotency-demo.db"));
builder.Services.AddSingleton<IPaymentGateway, DemoPaymentGateway>();
builder.Services.AddScoped<PaymentService>();

var app = builder.Build();

// EnsureCreated yalnız tədris demosu üçündür. Real layihədə EF Core migrations istifadə edin.
await using (var scope = app.Services.CreateAsyncScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PaymentsDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.EnsureCreatedAsync();
}

app.MapControllers();
app.Run();

public partial class Program;
