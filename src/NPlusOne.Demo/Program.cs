using NPlusOne.Demo.Data;
using NPlusOne.Demo.Services;

var options = DatabaseOptions.Create(Environment.GetEnvironmentVariable("SQLSERVER_CONNECTION_STRING"));
await using var db = new AppDbContext(options);
await DemoDataSeeder.SeedAsync(db);
var service = new OrderQueryService(db);

var slow = await service.GetWithNPlusOneAsync();
var fast = await service.GetProjectedAsync();
Console.WriteLine($"Sifariş sayı: {slow.Count}");
Console.WriteLine("N+1 variantı (12 sifariş üçün 13 sorğu):");
foreach (var order in slow.Take(3))
    Console.WriteLine($"  #{order.OrderId} | {order.CustomerName}");
Console.WriteLine("\nOptimallaşdırılmış DTO proyeksiyası (1 sorğu):");
foreach (var order in fast.Take(3))
    Console.WriteLine($"  #{order.OrderId} | {order.CustomerName} | cəm: {order.Total:0.00}");

