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

## Problem #003 — Idempotency: təkrar ödəniş sorğuları

### Ssenari

Müştəri ödəniş sorğusu göndərir, amma cavab şəbəkədə itir. Müştəri eyni əməliyyatı təkrar göndərir. Server sorğuları fərqləndirməsə, kartdan iki dəfə pul tutula bilər. Bu nümunə `src/Idempotency.Api` daxilində **Controller-based ASP.NET Core Web API** kimi qurulub.

### Axın

1. Müştəri `Idempotency-Key` header-i ilə əməliyyata unikal açar verir. Təkrar cəhdlərdə həmin açarı saxlayır.
2. API `[ApiController]` vasitəsilə body modelini yoxlayır; controller header və body-ni `PaymentService`-ə ötürür.
3. Servis `(CustomerId, IdempotencyKey)` üçün bazada unikal indekslə qorunan `Pending` ödəniş qeydi yaradır.
4. Eyni açarla təkrar sorğu gəlsə, məbləğ və valyuta fingerprint-i yoxlanır. Məlumat eynidirsə, tamamlanmış nəticə qaytarılır; fərqlidirsə `409 Conflict` verilir.
5. Gateway çağırışı açarla edilir. Timeout zamanı ödəniş `Pending` qalır; eyni açarla retry gateway-in də idempotency təmin etməsi şərti ilə davam etdirilə bilər.
6. Gateway nəticəsi bazada `Succeeded` və ya `Failed` kimi saxlanılır.

### Endpoint-i yoxlamaq

    dotnet run --project src/Idempotency.Api

API `POST /api/payments` endpoint-ini təqdim edir. Eyni body və eyni `Idempotency-Key` ilə sorğunu iki dəfə göndərin; eyni ödəniş ID-si və gateway transaction ID-si qaytarılmalıdır. Eyni açarı başqa məbləğ və ya valyuta ilə istifadə etdikdə `409 Conflict` alınır.

    curl -X POST http://localhost:5000/api/payments -H "Content-Type: application/json" -H "Idempotency-Key: order-2026-0001" -d "{\"customerId\":7,\"amount\":12.50,\"currency\":\"AZN\"}"

Demo SQLite-də `idempotency-demo.db` yaradır. `DemoPaymentGateway` saxta adapterdir və yaddaşdaxili dictionary istifadə edir; real gateway SDK ilə əvəz olunmalıdır.

### Vacib sərhədlər

- DB tranzaksiyası xarici gateway əməliyyatını atomik etmir. Gateway də idempotency key qəbul etməli və eyni key üçün əvvəlki nəticəni qaytarmalıdır.
- Timeout-dan sonra `Pending` qala bilər. Eyni key ilə retry və production-da əlavə reconciliation/background worker lazımdır.
- Açarın unikal indeksi paralel duplicate DB qeydlərini bloklayır. Xarici charge-ın da dublikat olmamasına gateway-in idempotency dəstəyi cavabdehdir.
- Demo `CustomerId`-ni request body-dən alır. Production API-də müştəri identifikatoru autentifikasiya olunmuş istifadəçinin claim-indən götürülməlidir.
- Demo `EnsureCreated` istifadə edir; real schema dəyişiklikləri üçün EF Core migrations seçin.

## Problem #004 — Pagination: offset və keyset

Pagination API iki Controller endpoint-i təqdim edir:

- `GET /api/articles?page=1&pageSize=20` — istənilən səhifəyə keçmək üçün `Skip/Take`; `pageSize` 1–100 aralığında yoxlanılır. Sıralama `PublishedAtUtc DESC, Id DESC` ilə sabit saxlanılır, DTO yalnız lazım olan sütunları qaytarır.
- `GET /api/articles/feed?pageSize=20` — növbəti səhifələr üçün keyset/cursor üsulu. Son elementin `PublishedAtUtc` və `Id` dəyərlərini `afterPublishedAtUtc` və `afterId` parametrləri ilə növbəti çağırışa ötürün.

İlk feed sorğusunda cursor göndərilmir. Cavabın `nextCursor` obyektini növbəti çağırışda istifadə edin. Eyni tarixli məqalələrin itməməsi üçün cursor həm tarixə, həm də unikal ID-yə əsaslanır. `pageSize + 1` sorğusu növbəti səhifənin olub-olmadığını tapır; əlavə sətir cavabdan çıxarılır.

Offset pagination istənilən səhifəyə birbaşa keçid verir, amma dərin səhifələrdə çoxlu sətri keçməli olur. Keyset pagination son görülmüş sıralama açarından sonrakı nəticələri alır və ardıcıl irəli hərəkət üçün uyğundur; təsadüfi səhifəyə keçidi təmin etmir. Sıralama sütunlarına uyğun composite index qurulub. Real sistemdə query planını ölçüb indeksləri faktiki filter və sıralamaya görə tənzimləyin.

Demo SQLite və `EnsureCreated` istifadə edir. Production tətbiqində schema dəyişiklikləri üçün EF Core migrations seçin. Cursor-u opaque və versiyalanan formatda saxlamaq API müqaviləsini sonradan dəyişməyi asanlaşdırır.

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
- src/Idempotency.Api: Controller-based ödəniş API-si, EF Core persistence, idempotency servisi və demo gateway
- tests/Idempotency.Tests: təkrar açar, fərqli payload conflict-i və Pending retry ssenariləri
- src/Pagination.Api: DTO proyeksiyası ilə offset və keyset pagination endpoint-ləri
- tests/Pagination.Tests: sabit sıralama, səhifələrin kəsişməməsi və cursor davamlılığı
- src/Overposting.Api: allow-list DTO və yalnız icazəli sahəni dəyişən Controller
- tests/Overposting.Tests: qorunan sahələrin dəyişmədiyini yoxlayan SQLite testləri

## İşə salmaq

.NET 10 SDK tələb olunur.

    dotnet restore
    dotnet test
    dotnet run --project src/NPlusOne.Demo
    dotnet run --project src/RaceCondition.Demo
    dotnet run --project src/Idempotency.Api
    dotnet run --project src/Pagination.Api
    dotnet run --project src/Overposting.Api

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
- Eyni idempotency key eyni payment-i qaytarır və gateway yalnız bir dəfə çağırılır.
- Eyni key fərqli amount ilə göndərildikdə `409 Conflict` alınır.
- Gateway timeout-dan sonra `Pending` payment eyni key ilə uğurla davam etdirilir.
- Offset pagination sabit tarix/ID sıralaması ilə səhifələr arasında təkrarlanan sətir qaytarmır.
- Keyset cursor eyni tarixli məqalələr daxil olmaqla növbəti nəticələri davam etdirir.
- Profil DTO-sunda olmayan `Email`, `IsAdmin` və `CreatedAtUtc` server dəyərləri saxlanılır; naməlum istifadəçi üçün `404` alınır.

Testlər SQLite in-memory bazasından istifadə edir və SQL Server quraşdırılması tələb etmir. Bu testlər sorğu məntiqi və sayını yoxlayır; real SQL Server performansı ayrıca ölçülməlidir.

## Problem #005 — Overposting / Mass Assignment

Profil yeniləmə endpoint-i `PUT /api/users/{id}/profile` yalnız ayrıca `UpdateProfileRequest` DTO-sunu qəbul edir. DTO-da yalnız dəyişdirilməsinə icazə verilən `DisplayName` var. Controller istifadəçini bazadan tapır, sonra yalnız həmin sahəni entity-yə köçürür.

```csharp
public sealed class UpdateProfileRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public required string DisplayName { get; init; }
}

var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
if (user is null) return NotFound();

user.DisplayName = request.DisplayName.Trim();
await db.SaveChangesAsync(cancellationToken);
```

`IsAdmin`, `Email` və `CreatedAtUtc` request DTO-da yoxdur. JSON body-yə əlavə edilmələri bu sahələri entity-yə bağlamır və dəyişdirmir. Entity-ni birbaşa body-dən qəbul edib `db.Update(user)` çağırmaq isə klientin qorunan sahələri dəyişməsinə imkan verə bilər. DTO-nun olması təkbaşına yetərli deyil: entity-də yalnız icazəli sahələri açıq şəkildə dəyişmək lazımdır.

Demo-da SQLite və `EnsureCreated` istifadə olunur; real layihədə migrations seçin. Bu nümunə overposting problemini təcrid etmək üçün autentifikasiyanı qurmur. Production-da route-dakı ID-ni cari istifadəçinin etibarlı authentication claim-i ilə yoxlayın (və ya ID-ni claim-dən götürün); admin üçün ayrıca, authorization ilə qorunan endpoint yaradın.

### İşə salmaq və yoxlamaq

    dotnet run --project src/Overposting.Api
    dotnet test tests/Overposting.Tests

İlkin nümunə istifadəçiləri `GET /api/users/1` ilə görün. Profil adını yeniləmək üçün:

    curl -X PUT http://localhost:5000/api/users/1/profile -H "Content-Type: application/json" -d "{\"displayName\":\"Leyla\",\"isAdmin\":true,\"email\":\"attacker@example.com\"}"

Cavabda ad dəyişir; `isAdmin` və `email` əvvəlki kimi qalır. Testlər icazəli sahənin dəyişməsini, qorunan sahələrin saxlanmasını və mövcud olmayan ID üçün `404` cavabını yoxlayır.
