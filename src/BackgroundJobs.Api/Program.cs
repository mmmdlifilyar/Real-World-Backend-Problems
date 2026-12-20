using BackgroundJobs.Api;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddDbContext<JobsDbContext>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("Jobs") ?? "Data Source=background-jobs.db"));
builder.Services.AddScoped<InvoiceProcessor>();
builder.Services.AddHostedService<InvoiceWorker>();
var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<JobsDbContext>().Database.EnsureCreatedAsync();
}
app.MapControllers();
app.Run();
