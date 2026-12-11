# Real-World Backend Problems

Backend mühəndisliyində real layihələrdə rast gəlinən problemlərin C# və .NET ilə öyrənilməsi. Hər mövzuda əvvəl problemli yanaşma, sonra ölçülə bilən və izah olunan həll göstərilir.

## Problem #001 — N+1 Query (EF Core)

Ssenari: sifarişlər siyahısı və hər sifarişin müştəri adı göstərilməlidir.

### Problem

Əvvəlcə sifarişləri alıb sonra hər sifariş üçün ayrıca müştəri sorğusu göndərilir. N sifariş olduqda ümumi sorğu sayı 1 + N olur. Məsələn, 100 sifariş 101 DB gediş-gəlişi yaradır; gecikmə və verilənlər bazası yükü artır.

Problemli məntiq:

    var orders = await db.Orders.ToListAsync(); // 1 sorğu
    foreach (var order in orders)
    {
        var customer = await db.Customers
            .SingleAsync(x => x.Id == order.CustomerId); // hər sifarişə +1
    }

### Həll

API yalnız lazım olan sahələri qaytarmalıdır. Navigation property üzərindən DTO-ya proyeksiya EF Core-a məlumatı bir SQL sorğusunda əldə etməyə imkan verir:

    var orders = await db.Orders
        .AsNoTracking()
        .OrderBy(x => x.Id)
        .Select(x => new OrderSummaryDto(
            x.Id, x.CreatedAt, x.Customer.FullName,
            x.OrderItems.Sum(item => (decimal?)item.Price) ?? 0m))
        .ToListAsync();

Bu yanaşma entity qrafının hamısını yaddaşa yükləmir, yalnız tələb olunan sahələri oxuyur. AsNoTracking oxu sorğusunda entity izləmə xərcini də aradan qaldırır.

### Sorğu sayı

| Variant | SQL sorğusu |
| --- | ---: |
| Problemli: ilkin sifariş sorğusu + hər sifariş üçün müştəri sorğusu | N + 1 |
| DTO proyeksiyası | 1 |

Include əlaqəli entity-ni yükləmək üçün uyğun ola bilər. Cavab üçün yalnız bir neçə sahə lazımdırsa DTO proyeksiyası adətən daha səmərəli və aydın olur. Bir neçə kolleksiyanı Include etmək böyük join və təkrarlanan sətirlər yarada bilər.

## Layihə quruluşu

- src/NPlusOne.Demo: DbContext, modellər, demo məlumatları və iki sorğu variantı
- tests/NPlusOne.Tests: SQL interceptor ilə sorğu sayını yoxlayan testlər

## İşə salmaq

.NET 10 SDK tələb olunur.

    dotnet restore
    dotnet test
    dotnet run --project src/NPlusOne.Demo

Standart halda SQLite istifadə olunur və nplusone-demo.db faylı yaradılır. İlk icrada cədvəllər və 12 sifarişlik demo məlumatı avtomatik əlavə edilir.

### SQL Server ilə

PowerShell-də bağlantı sətrini verib tətbiqi başladın:

    $env:SQLSERVER_CONNECTION_STRING = "Server=localhost;Database=NPlusOneDemo;Trusted_Connection=True;TrustServerCertificate=True"
    dotnet run --project src/NPlusOne.Demo

SQL Server-də də ilk icrada cədvəllər və demo məlumatı avtomatik qurulur. Production tətbiqində EnsureCreated əvəzinə EF Core migrations, sirlərin təhlükəsiz saxlanması və ayrıca deployment addımları seçilməlidir.

## Testlərin yoxladığı

- 3 sifariş üçün problemli metod 4 DB əmri işlədir (1 + 3).
- DTO proyeksiyası 1 DB əmri işlədir.
- Müştəri adları və sifariş cəmləri doğrudur.

Testlər SQLite in-memory bazasından istifadə edir və SQL Server quraşdırılması tələb etmir. Bu testlər sorğu məntiqi və sayını yoxlayır; real SQL Server performansı ayrıca ölçülməlidir.

