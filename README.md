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

## Problem #002 — Race Condition: sifariş zamanı stok yarışı

### Ssenari

Məhsuldan cəmi 1 ədəd qalıb. Eyni anda iki müştəri son məhsulu sifariş edir. Hər iki sorğu stok dəyərini `1` görüb sifarişi qəbul edərsə, bir məhsul üçün iki sifariş yarana bilər. Bu, biznes invariantının pozulmasıdır: **qəbul olunmuş sifarişlərin ümumi miqdarı mövcud stokdan artıq olmamalıdır**.

### Problemli yanaşma

`CreateOrderUnsafeAsync` əvvəlcə məhsulu oxuyur, sonra yaddaşdakı `Stock` dəyərini yoxlayır və nəhayət dəyişiklikləri yazır. İki ayrı `DbContext` eyni vaxtda oxuyanda belə ardıcıllıq mümkündür:

1. Sorğu A stok `1` oxuyur.
2. Sorğu B stok `1` oxuyur.
3. Hər ikisi `Stock >= 1` şərtini keçir.
4. Hər ikisi sifariş yaradır və stokun yeni dəyərini `0` yazır.

Sonda stok `0` görünə bilər, amma iki sifariş qəbul edilib. Burada `SaveChanges`-in öz tranzaksiyası kifayət etmir: o, hər sorğunun yazılarını atomik edir, amma əvvəl oxunan stokun başqa sorğu tərəfindən dəyişmədiyini təmin etmir. Təhlükəli metod qəsdən nümayiş üçündür; real sifariş yaratmaq üçün istifadə edilməməlidir.

### Həll: şərtli atomik UPDATE

`CreateOrderSafelyAsync` stok yoxlamasını və azaltmanı bir SQL əməliyyatında birləşdirir:

```csharp
var updatedRows = await db.Products
    .Where(p => p.Id == productId && p.Stock >= quantity)
    .ExecuteUpdateAsync(update => update
        .SetProperty(p => p.Stock, p => p.Stock - quantity));
```

Bu əməliyyat üçün verilənlər bazası ya uyğun sətri bir dəfə yeniləyir, ya da heç nəyi dəyişmir. `updatedRows == 1` olduqda stok uğurla rezerv edilib və sifariş yazılır. `updatedRows == 0` olduqda məhsul yoxdur və ya stok çatmır, ona görə sifariş qəbul edilmir. Stok yenilənməsi ilə sifariş sətrinin yazılması açıq tranzaksiyada saxlanılır: sifarişin yazılması uğursuz olarsa, stok azalması da rollback edilir.

`ExecuteUpdateAsync` birbaşa SQL UPDATE göndərir və EF change tracker-i avtomatik yeniləmir. Ona görə həmin `DbContext`-də əvvəlcədən yüklənmiş `Product` obyektinin `Stock` dəyərinə arxalanmaq olmaz; demo da yenilənmiş vəziyyəti ayrıca sorğu ilə oxuyur.

### Alternativ: optimistic concurrency

EF Core concurrency token (məsələn, SQL Server-də `rowversion`) vasitəsilə köhnəlmiş dəyərə əsaslanan yazını aşkar edə bilər. Rəqabət yarananda `DbUpdateConcurrencyException` atılır və tətbiq yenidən cəhd etmək, əməliyyatı rədd etmək və ya istifadəçiyə məlumat vermək qərarını verir. Bu yanaşma faydalıdır, amma conflict handling tələb edir. Nümunədə şərtli UPDATE daha birbaşa stok invariantını qoruyur.

### Vacib sərhədlər

- `quantity` sıfırdan böyük olmalıdır; nümunə bunu tətbiq səviyyəsində yoxlayır.
- Verilənlər bazasındakı `Stock >= 0` CHECK constraint əlavə müdafiə qatıdır.
- Bu demo eyni verilənlər bazasına yazan sorğular üçün atomikliyin əsasını göstərir. Eyni sifariş sorğusunun retry-ləri üçün ayrıca idempotency açarı lazımdır.
- Ödəniş kimi yavaş xarici əməliyyatı DB tranzaksiyasının içində gözlətmək olmaz. Real sistemlərdə stok rezervasiyası, ödəniş və kompensasiya addımları ayrıca dizayn olunur.
- Testlər SQLite in-memory istifadə edir. SQLite nəticəsi atomik UPDATE məntiqini yoxlayır, amma SQL Server-in yüksək paralellik davranışını tam modelləşdirmir.

### Sorğu sayı

| Variant | SQL sorğusu |
| --- | ---: |
| Problemli: ilkin sifariş sorğusu + hər sifariş üçün müştəri sorğusu | N + 1 |
| DTO proyeksiyası | 1 |

Include əlaqəli entity-ni yükləmək üçün uyğun ola bilər. Cavab üçün yalnız bir neçə sahə lazımdırsa DTO proyeksiyası adətən daha səmərəli və aydın olur. Bir neçə kolleksiyanı Include etmək böyük join və təkrarlanan sətirlər yarada bilər.

## Layihə quruluşu

- src/NPlusOne.Demo: DbContext, modellər, demo məlumatları və iki sorğu variantı
- tests/NPlusOne.Tests: SQL interceptor ilə sorğu sayını yoxlayan testlər
- src/RaceCondition.Demo: stok və sifariş modelləri, təhlükəli və şərtli atomik həll
- tests/RaceCondition.Tests: bir ədəd stok üçün yalnız bir sifarişin qəbul edildiyini yoxlayan testlər

## İşə salmaq

.NET 10 SDK tələb olunur.

    dotnet restore
    dotnet test
    dotnet run --project src/NPlusOne.Demo
    dotnet run --project src/RaceCondition.Demo

Standart halda SQLite istifadə olunur və nplusone-demo.db faylı yaradılır. İlk icrada cədvəllər və 12 sifarişlik demo məlumatı avtomatik əlavə edilir.

Race condition demosu ayrıca `race-condition-demo.db` faylı yaradır. İlk başladılmada təhlükəsiz sifariş bir ədəd stokdan birini istifadə edir. Eyni nəticəni yenidən görmək üçün həmin DB faylını silib demo proqramını yenidən başladın.

### SQL Server ilə

PowerShell-də bağlantı sətrini verib tətbiqi başladın:

    $env:SQLSERVER_CONNECTION_STRING = "Server=localhost;Database=NPlusOneDemo;Trusted_Connection=True;TrustServerCertificate=True"
    dotnet run --project src/NPlusOne.Demo

SQL Server-də də ilk icrada cədvəllər və demo məlumatı avtomatik qurulur. Production tətbiqində EnsureCreated əvəzinə EF Core migrations, sirlərin təhlükəsiz saxlanması və ayrıca deployment addımları seçilməlidir.

## Testlərin yoxladığı

- 3 sifariş üçün problemli metod 4 DB əmri işlədir (1 + 3).
- DTO proyeksiyası 1 DB əmri işlədir.
- Müştəri adları və sifariş cəmləri doğrudur.
- Stok 1 olduqda şərtli atomik UPDATE ilə birinci sifariş qəbul, ikinci sifariş rədd edilir; stok 0 və sifariş sayı 1 qalır.
- Sıfır və mənfi sifariş miqdarı rədd edilir və DB dəyişmir.

Testlər SQLite in-memory bazasından istifadə edir və SQL Server quraşdırılması tələb etmir. Bu testlər sorğu məntiqi və sayını yoxlayır; real SQL Server performansı ayrıca ölçülməlidir.
