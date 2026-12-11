using Microsoft.EntityFrameworkCore;
using RaceCondition.Demo.Data;
using RaceCondition.Demo.Models;
using RaceCondition.Demo.Services;

var databasePath = Path.Combine(Environment.CurrentDirectory, "race-condition-demo.db");
var options = new DbContextOptionsBuilder<InventoryDbContext>()
    .UseSqlite($"Data Source={databasePath}")
    .Options;

await using (var db = new InventoryDbContext(options))
{
    await db.Database.EnsureCreatedAsync();
    if (!await db.Products.AnyAsync())
    {
        db.Products.AddRange(
            new Product { Name = "Limited stock product", Stock = 1 },
            new Product { Name = "Product with more stock", Stock = 5 });
        await db.SaveChangesAsync();
    }
}

await using (var db = new InventoryDbContext(options))
{
    var service = new OrderService(db);
    var product = await db.Products.OrderBy(x => x.Id).FirstAsync();
    var result = await service.CreateOrderSafelyAsync(product.Id, 1);
    Console.WriteLine(result.Message);
}

await using (var db = new InventoryDbContext(options))
{
    var product = await db.Products.OrderBy(x => x.Id).FirstAsync();
    var orderCount = await db.Orders.CountAsync(x => x.ProductId == product.Id);
    Console.WriteLine($"Qalıq stok: {product.Stock}; yaradılmış sifariş sayı: {orderCount}.");
    Console.WriteLine("Demo bazasını yenidən başlatmaq üçün race-condition-demo.db faylını silin.");
}
