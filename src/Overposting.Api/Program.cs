using Microsoft.EntityFrameworkCore;
using Overposting.Api.Data;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddDbContext<UsersDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Users") ?? "Data Source=overposting-demo.db"));

var app = builder.Build();

// EnsureCreated yalnız öyrənmə demosu üçündür; real tətbiqdə EF Core migrations istifadə edin.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Users.AnyAsync())
    {
        db.Users.AddRange(
            new User { DisplayName = "Aysel", Email = "aysel@example.com", IsAdmin = false },
            new User { DisplayName = "Admin", Email = "admin@example.com", IsAdmin = true });
        await db.SaveChangesAsync();
    }
}

app.MapControllers();
app.Run();

public partial class Program;
