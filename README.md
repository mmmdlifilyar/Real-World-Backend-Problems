# Real-World Backend Problems

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![C#](https://img.shields.io/badge/C%23-239120)
![EF Core](https://img.shields.io/badge/EF%20Core-SQLite-blue)

Bu layihənin məqsədi real backend sistemlərində rast gəlinən problemləri reproduksiya etmək, səbəblərini anlamaq, düzgün həll etmək və avtomatlaşdırılmış testlərlə təsdiqləməkdir.

Nümunələr C# və ASP.NET Core ilə hazırlanıb. Hər mövzuda problemi kiçik bir ssenariyə endirir, həllin necə işlədiyini və hansı hallarda məhdud qaldığını göstəririk.

## Yanaşma

1. **Reproduksiya:** problemin hansı şəraitdə yarandığını nümunə üzərində göstərmək.
2. **Analiz:** səbəbi və müşahidə olunan nəticəni izah etmək.
3. **Həll:** uyğun yanaşmanı kodda tətbiq etmək.
4. **Yoxlama:** gözlənilən davranışı avtomatik testlərlə təsdiqləmək.

Hər nümunə ayrıca işə salına bilər. Testlər seçilmiş ssenariləri yoxlayır; real sistemdə yük, verilənlər bazası və inteqrasiya şərtləri ayrıca qiymətləndirilməlidir.

## Mündəricat

| # | Mövzu | Problem | Həll | Kod | Test |
|---|-------|---------|------|-----|------|
| 01 | [N+1 Queries (Təkrar sorğular)](#problem-01-n-plus-one) | Dövrün içində əlavə sorğular | DTO proyeksiyası | [Kod](src/NPlusOne.Demo) | [Test](tests/NPlusOne.Tests) |
| 02 | [Inventory Race Condition (Stok yarışı)](#problem-02-inventory-race) | Paralel sorğularda stokun səhv azalması | Atomik `UPDATE` + tranzaksiya | [Kod](src/RaceCondition.Demo) | [Test](tests/RaceCondition.Tests) |
| 03 | [Idempotent Payments (Təkrar ödənişlər)](#problem-03-idempotent-payments) | Retry zamanı ikiqat ödəniş | Idempotency key | [Kod](src/Idempotency.Api) | [Test](tests/Idempotency.Tests) |
| 04 | [Offset and Keyset Pagination (Səhifələmə)](#problem-04-pagination) | Offset ilə yavaşlama və təkrarlanan nəticələr | Keyset (cursor) pagination | [Kod](src/Pagination.Api) | [Test](tests/Pagination.Tests) |
| 05 | [Overposting (Qorunan sahələrin dəyişməsi)](#problem-05-overposting) | İstifadəçi qorunan sahələri dəyişir | Ayrıca giriş modeli (DTO) | [Kod](src/Overposting.Api) | [Test](tests/Overposting.Tests) |
| 06 | [Transactional Outbox (Etibarlı mesaj çatdırılması)](#problem-06-transactional-outbox) | Sifariş yazılır, bildiriş itir | DB outbox və retry worker | [Kod](src/Outbox.Api) | [Test](tests/Outbox.Tests) |
| 07 | [Optimistic Concurrency (Köhnə məlumatın üzərinə yazılma)](#problem-07-optimistic-concurrency) | Köhnə versiya yenini əvəz edir | Version token və `409 Conflict` | [Kod](src/Concurrency.Api) | [Test](tests/Concurrency.Tests) |
| 08 | [Rate Limiting (Sorğulara limit)](#problem-08-rate-limiting) | Həddən artıq sorğular | Müştəriyə görə Fixed Window limiti | [Kod](src/RateLimiting.Api) | [Test](tests/RateLimiting.Tests) |
| 09 | [Cache Invalidation (Köhnə cache)](#problem-09-cache-invalidation) | Qiymət dəyişəndə cache köhnə qalır | Cache Aside və outbox ilə silmə | [Kod](src/CacheInvalidation.Api) | [Test](tests/CacheInvalidation.Tests) |
| 10 | [Background Jobs and Duplicate Processing](#problem-10-background-jobs) | Worker eyni işi təkrar emal edir | Unikal indeks və atomik yazı | [Kod](src/BackgroundJobs.Api) | [Test](tests/BackgroundJobs.Tests) |

---

<a id="problem-01-n-plus-one"></a>
## 01. N+1 Queries — Təkrar DB sorğuları

**Problem.** Sifarişlər alındıqdan sonra dövrün içində hər sifarişin müştərisi ayrıca sorğulanır. N sifariş üçün `1 + N` sorğu icra olunur, məsələn 100 sifariş 101 sorğu deməkdir. Kiçik datasetdə hiss olunmur, amma data və bazaya gecikmə artdıqca cavab vaxtı kəskin uzanır.

**Həll.** Lazım olan sifariş və müştəri sahələri bir LINQ sorğusunda DTO-ya proyeksiya edilir. EF Core bunu tək SQL-ə çevirir və yalnız cavabda istifadə olunan sütunları gətirir.

**Nəticə.** 3 sifariş üçün problemli variant **4 SQL əmri**, proyeksiya isə **1 SQL əmri** icra edir. Testlər bu fərqi SQL interceptor ilə sayır.

[Kod](src/NPlusOne.Demo) · [Test](tests/NPlusOne.Tests)

<a id="problem-02-inventory-race"></a>
## 02. Inventory Race Condition — Stok yarışı

**Problem.** Stok əvvəl oxunur, sonra ayrıca yenilənir. İki sorğu eyni stok dəyərini oxuyub yoxlamadan keçə bilər və hər ikisi sifariş yaradır. Bu, klassik *read-modify-write* yarışıdır.

**Həll.** Yoxlama və azaltma eyni əməliyyatda edilir: `UPDATE ... WHERE Stock >= quantity`. Baza bunu atomik icra etdiyi üçün yalnız uyğun gələn ilk sorğu sətri yeniləyir. Yenilənən sətir sayı `0`-dırsa, məhsul yoxdur və ya stok çatmır. Stokun azalması və sifarişin yazılması bir tranzaksiyadadır, sifariş yaranmasa stok geri qaytarılır.

**Test.** Stok 1 olduqda iki ayrı `DbContext` ilə ardıcıl sifariş cəhdi edilir: birinci qəbul olunmalı, ikinci rədd edilməlidir. Sonda stokun 0, sifariş sayının isə 1 olduğu yoxlanır.

[Kod](src/RaceCondition.Demo) · [Test](tests/RaceCondition.Tests)

<a id="problem-03-idempotent-payments"></a>
## 03. Idempotent Payments — Təkrar ödənişlər

**Problem.** Ödəniş uğurla icra olunsa da cavab müştəriyə çatmaya bilər. Müştəri timeout-u uğursuzluq sanıb sorğunu təkrar göndərərsə, idempotent olmayan API ikinci dəfə pul tuta bilər.

**Həll.** Müştəri hər biznes əməliyyatı üçün sabit bir **idempotency key** göndərir (retry zamanı dəyişmir). API `(CustomerId, IdempotencyKey)` cütünü unikal saxlayır:

- eyni key və eyni məbləğ/valyuta: saxlanmış nəticə qaytarılır;
- eyni key, fərqli payload: `409 Conflict`;
- ilk cəhd `Pending` qalıbsa: eyni key ilə davam etmək olur.

**Məhdudiyyət.** Unikal indeks paralel təkrarların eyni qeydi yaratmasının qarşısını alır, amma xarici ödənişi atomik etmir. Gateway də idempotency key qəbul etməli və təkrar çağırışda əvvəlki nəticəni qaytarmalıdır.

[Kod](src/Idempotency.Api) · [Test](tests/Idempotency.Tests)

<a id="problem-04-pagination"></a>
## 04. Offset and Keyset Pagination — Səhifələmə

**Problem.** Offset pagination (`Skip/Take`) səhifə nömrəsi ilə işləyir. `Skip` böyüdükcə baza əvvəlki sətirləri tapıb ötürməli olur, yəni dərin səhifələr yavaşlayır. Səhifələrə baxış zamanı yeni qeydlər əlavə olunarsa, mövqelər sürüşür və bəzi elementlər təkrarlanır və ya buraxılır.

**Həll.** Keyset pagination son cavabdakı sıralama dəyərlərini *cursor* kimi qəbul edir və həmin nöqtədən sonrakı qeydləri axtarır. Sıralama sabit olmalıdır: tarixlə yanaşı unikal `Id` istifadə olunur ki, eyni tarixli qeydlər də birmənalı düzülsün. Sıralama sütunlarına uyğun indeks sorğunu sürətləndirir.

**Kompromis.** Uzun siyahıda ardıcıl irəli hərəkət və feed üçün uyğundur, amma ixtiyari səhifəyə (məsələn, 8-ci) keçid vermir.

[Kod](src/Pagination.Api) · [Test](tests/Pagination.Tests)

<a id="problem-05-overposting"></a>
## 05. Overposting — Qorunan sahələrin dəyişməsi

**Problem.** Entity birbaşa request body-dən qəbul edildikdə model binder JSON-dakı uyğun property-ləri entity-yə yazır. Müştəri `IsAdmin`, `CreatedAtUtc` kimi daxili sahələri də göndərib dəyişə bilər. `db.Update(request)` də təhlükəlidir, çünki EF bütün sahələri dəyişmiş kimi işarələyə bilər.

**Həll.** `UpdateProfileRequest` ayrıca giriş modelidir və yalnız dəyişməsinə icazə verilən `DisplayName` sahəsini saxlayır. Controller mövcud entity-ni bazadan yükləyir və dəyəri açıq şəkildə həmin property-yə köçürür. Request-də əlavə göndərilən sahələr entity-yə tətbiq olunmur.

**Məhdudiyyət.** DTO overposting-in qarşısını alır, amma authorization-u əvəz etmir. İstifadəçinin yalnız öz profilini dəyişdiyi ayrıca yoxlanmalıdır, istifadəçi ID-sini request-dən etibarlı saymaq olmaz.

[Kod](src/Overposting.Api) · [Test](tests/Overposting.Tests)

<a id="problem-06-transactional-outbox"></a>
## 06. Transactional Outbox — Etibarlı mesaj çatdırılması

**Problem.** Sifariş DB-yə yazılandan sonra bildiriş servisi sıradan çıxa bilər. Sifariş və xarici servis fərqli sistemlərdə olduğundan, adi DB transaction-u bu iki əməliyyatı birlikdə təmin etmir. Nəticədə sifariş mövcud olur, amma ona aid mesaj itir.

**Həll.** Sifariş və göndərilməli mesaj eyni DB transaction-u daxilində `Orders` və `OutboxMessages` cədvəllərinə yazılır. Background worker göndərilməmiş mesajları oxuyur, xarici servisə çatdırır və uğur olduqda tamamlanmış kimi qeyd edir. Xəta baş versə mesaj bazada qalır və gecikmə ilə yenidən yoxlanır. Alıcı tərəfdə `MessageId` unikal saxlanır ki, təkrar çatdırılma eyni əməliyyatı ikinci dəfə tətbiq etməsin.

**Test.** Demo publisher ilk cəhddə xəta yaradır, növbəti cəhddə uğurla çatdırır. Testlər mesajın `Pending` qalmasını, yeni scope ilə yenidən cəhd zamanı tamamlanmasını və alıcının eyni mesajı bir dəfə qeyd etməsini yoxlayır.

**Məhdudiyyət.** Bu nümunə tək worker ilə işləyir. Bir neçə tətbiq instansiyası eyni outbox-u oxuyacaqsa, mesajları worker-lər arasında atomik bölüşdürmək üçün claim və ya lease mexanizmi əlavə olunmalıdır. Outbox mesajı itməmək üçün ən azı bir dəfə çatdırır; alıcı yenə də təkrar mesajlara hazır olmalıdır.

[Kod](src/Outbox.Api) · [Test](tests/Outbox.Tests)

<a id="problem-07-optimistic-concurrency"></a>
## 07. Optimistic Concurrency — Köhnə məlumatın üzərinə yazılma

**Problem.** İki redaktor eyni məqaləni eyni versiyada açıb dəyişəndə, sonuncu sorğu birincinin yeniləməsini səssizcə silə bilər. Hər iki müştəri köhnə məlumat əsasında işlədiyinə görə API bu vəziyyəti aşkar etməlidir.

**Həll.** Məqalədəki `Version` sahəsi EF Core concurrency token kimi qurulur. `GET` cavabı versiyanı müştəriyə verir; `PUT` həmin versiyanı geri göndərir. Sorğu köhnə versiyadadırsa və ya iki yazı arasında başqa dəyişiklik baş verirsə, API `409 Conflict` qaytarır. Müştəri məqaləni yenidən oxuyub dəyişikliklərini aktual məlumat üzərində tətbiq edə bilər.

**Test.** Testlər versiyanın uğurlu yeniləmədə artmasını, stale request-in əvvəlki nəticəni əvəz etməməsini və eyni versiyanı oxumuş iki ayrı `DbContext` arasında ikinci yazının concurrency xətası almasını yoxlayır.

[Kod](src/Concurrency.Api) · [Test](tests/Concurrency.Tests)

<a id="problem-08-rate-limiting"></a>
## 08. Rate Limiting — Sorğulara limit qoyulması

**Problem.** Bir müştərinin qısa müddətdə çox sayda sorğu göndərməsi API resurslarını tükədə və digər müştərilərin xidmətinə mənfi təsir göstərə bilər.

**Həll.** ASP.NET Core-un Fixed Window limiter-i API key autentifikasiyası ilə müəyyən edilən müştəri ID-si əsasında hər müştəri üçün ayrıca sayğac aparır. Bu nümunədə hər müştəriyə dəqiqədə 5 sorğu icazə verilir. Limit aşıldıqda API `429 Too Many Requests` statusu və `Retry-After` başlığı ilə cavab verir; əlavə sorğular növbəyə yığılmır. Bu yanaşmanın məhdudiyyəti pəncərə sərhədlərindədir: bir pəncərənin sonunda və növbəti pəncərənin əvvəlində göndərilən sorğular qısa müddətə limitdən artıq yüklənməyə səbəb ola bilər.

**Digər alqoritmlər:**

* **Sliding Window:** Limiti sabit pəncərələr əvəzinə sürüşən pəncərə üzrə hesablayır, nəticədə sərhəd anındakı yüklənmə problemi aradan qalxır və yük daha bərabər paylanır.
* **Token Bucket:** Sorğular tokenlərlə idarə olunur. Boş qalan müddətdə toplanan tokenlər qısamüddətli yüklənməyə imkan verir, uzunmüddətli orta sorğu sürəti isə məhdud saxlanılır.
* **Concurrency:** Vaxt üzrə sorğu sayını deyil, eyni anda icra olunan sorğuların sayını məhdudlaşdırır.

**Qeyd.** `appsettings.json`-dakı `demo-key-customer-a` və `demo-key-customer-b` açarları yalnız lokal demo məqsədi daşıyır və real autentifikasiya məlumatı deyil. Limiter sayğacları tətbiqin yaddaşında saxlanılır; bir neçə instansiya arasında ortaq limit tətbiq etmək üçün API gateway və ya paylaşılan (distributed) limiter tələb olunur.

[Kod](src/RateLimiting.Api) · [Test](tests/RateLimiting.Tests)

---

<a id="problem-09-cache-invalidation"></a>
## 09. Cache Invalidation — Köhnə məlumat

**Reproduksiya.** Məhsulun qiyməti əvvəl 100 AZN-dir. İlk GET nəticəni Redis-də saxlayır. PUT qiyməti 150 AZN edir, növbəti GET isə invalidation işlənənə qədər 100 AZN qaytara bilər.

**Səbəb.** DB və Redis ayrı sistemlərdir. DB yazısından sonra cache silinməsi uğursuz ola bilər. Paralel GET köhnə DB nəticəsini oxuyub silinmədən sonra cache-ə də yaza bilər.

**Həll.** GET Cache Aside ilə işləyir və nəticəni 10 dəqiqə saxlayır. PUT qiyməti və invalidation mesajını eyni DB tranzaksiyasında yazır. Worker hər 5 saniyədə gözləyən mesajları emal edir. Redis silmə əməliyyatı uğursuz olduqda mesaj növbəti cəhd üçün qalır.

**Məhdudiyyət.** Bu həll cache-in dərhal uyğunluğunu təmin etmir. Paralel köhnə oxuma sonradan cache-i doldura bilər. TTL müddəti məhdudlaşdırır. Daha sərt tələblər üçün aktual versiyaya əsaslanan key və ya koordinasiya lazımdır. Nümunədə worker tək instansiya üçün nəzərdə tutulub.

**Test.** SQLite və yaddaş cache-i ilə köhnə qiymət, invalidation, uğursuz silmənin təkrarı və olmayan məhsul yoxlanır. Redis bağlantısı ayrıca inteqrasiya yoxlaması tələb edir.

[Kod](src/CacheInvalidation.Api) · [Test](tests/CacheInvalidation.Tests)

---

<a id="problem-10-background-jobs"></a>
## 10. Background Jobs and Duplicate Processing — Təkrar emal

**Reproduksiya.** Worker hesab-fakturanı saxlayıb sifarişi tamamlanmış kimi qeyd etməzdən əvvəl dayansa, növbəti işə düşmədə eyni sifarişi yenidən götürə bilər. İki worker də eyni işi oxuya bilər.

**Həll.** `Invoice.OrderId` üçün unikal indeks yaradılır. Hesab-faktura və sifarişin tamamlanma işarəsi bir `SaveChangesAsync` daxilində saxlanır. Worker gözləyən sifarişləri periodik emal edir. Yazı uğursuz olduqda növbəti dövrdə yenidən yoxlayır.

**Test.** SQLite üzərində təkrar emalın bir hesab-faktura saxladığı və unikal indeksin ikinci yazını rədd etdiyi yoxlanır.

**Məhdudiyyət.** Nümunə hesab-fakturanı eyni bazada yaradır. Xarici servis üçün ayrıca idempotency key tələb olunur. Böyük həcmdə işdə atomik claim və lease mexanizmi faydalıdır.

[Kod](src/BackgroundJobs.Api) · [Test](tests/BackgroundJobs.Tests)

---

## Başlamaq

**Tələb:** [.NET 10 SDK](https://dotnet.microsoft.com/download)

```bash
dotnet restore
dotnet test
```

Nümunələri ayrıca işə salmaq üçün:

```bash
dotnet run --project src/NPlusOne.Demo
dotnet run --project src/RaceCondition.Demo
dotnet run --project src/Idempotency.Api
dotnet run --project src/Pagination.Api
dotnet run --project src/Overposting.Api
dotnet run --project src/Outbox.Api
dotnet run --project src/Concurrency.Api
dotnet run --project src/RateLimiting.Api
dotnet run --project src/CacheInvalidation.Api
dotnet run --project src/BackgroundJobs.Api
```

API endpoint-ləri:

- `POST /api/payments` — `Idempotency-Key` header-i ilə ödəniş nümunəsi.
- `GET /api/articles` və `GET /api/articles/feed` — offset və cursor pagination.
- `GET /api/users/{id}` və `PUT /api/users/{id}/profile` — profil nümunəsi.
- `POST /api/orders` və `GET /api/orders/{id}` — sifariş və outbox nümunəsi.
- `GET /api/articles/{id}` və `PUT /api/articles/{id}` — versiya yoxlaması ilə məqalə yeniləmə.
- `GET /api/rate-limit/check` — `X-Demo-Api-Key` header-i ilə müştəriyə görə rate limit nümunəsi.
- `GET /api/products/42` və `PUT /api/products/42/price` — cache və qiymət yeniləmə nümunəsi.

Cache nümunəsi üçün Redis-i lokalda `localhost:6379` ünvanında başladın və ya `ConnectionStrings:Redis` dəyərini dəyişin. PUT body nümunəsi `{"price":150}` şəklindədir.

Tətbiqlər SQLite bazasını ilk işə salmada yaradır; `.db` faylları Git-ə əlavə edilmir.

## Layihə quruluşu

```
src/      Hər mövzu üçün ayrıca demo və ya API
tests/    Nümunələrin avtomatlaşdırılmış testləri
```

Testlər bunları yoxlayır: SQL əmrlərinin sayı, stok invariantı, eyni idempotency key-in təkrar istifadəsi, səhifələrin davamlılığı, profilin qorunan sahələrinin dəyişməməsi, outbox retry-si, alıcıda təkrar mesajın emal olunmaması concurrency konfliktinin tutulması və müştərilər üçün limitlərin ayrı saxlanması.

## Qeydlər

- Nümunələr lokal işə salmaq asan olsun deyə **SQLite** və `EnsureCreated` istifadə edir. Bu, SQL Server və ya PostgreSQL-də performans nəticəsini əvəz etmir.
- Real tətbiqdə schema dəyişiklikləri üçün **migrations**, istehsal bazasında isə inteqrasiya testləri və query plan ölçmələri əlavə olunmalıdır.
- Overposting nümunəsi autentifikasiya quruluşunu əhatə etmir.
- Outbox demo publisher ilk göndərişdə qəsdən xəta verir, sonra mesajı lokal demo alıcısına ötürür. Production broker adapteri və bir neçə worker üçün mesaj claim mexanizmi ayrıca qurulmalıdır.
- Concurrency nümunəsi SQLite-da integer `Version` token istifadə edir. Production-da bütün yeniləmə yolları versiyanı dəyişməli; SQL Server-də DB-generated `rowversion` alternativ ola bilər.
