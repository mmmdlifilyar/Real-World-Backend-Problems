# Real-World Backend Problems

C# və ASP.NET Core ilə backend-də rast gəlinən problemləri kiçik nümunələr üzərində araşdırıram. Hər nümunədə problemin necə yarandığı, həllin kodda necə göründüyü və testlə necə yoxlandığı göstərilir.

Hazırda repository-də EF Core, relational verilənlər bazaları və API dizaynı ilə bağlı beş mövzu var.

## Mövzular

### 01. N+1 sorğuları

Sifarişləri aldıqdan sonra dövrün içində hər sifarişin müştərisini ayrıca sorğulasaq, sorğu sayı sifariş sayı ilə birlikdə artır: N sifariş üçün 1 + N sorğu. Bu, eyni məlumatı bir neçə dəfə bazadan istəməyə və cavab vaxtının uzanmasına səbəb olur. DTO proyeksiyasında lazım olan sifariş və müştəri sahələrini bir LINQ sorğusunda seçirik; EF Core bunu bir SQL sorğusuna çevirir. Nümunədə üç sifariş üçün problemli variant 4 SQL əmri, proyeksiya isə 1 SQL əmri icra edir.

Kod: [NPlusOne.Demo](src/NPlusOne.Demo) · Testlər: [NPlusOne.Tests](tests/NPlusOne.Tests)

### 02. Stok yenilənməsində race condition

Problem stokun oxunması ilə yenilənməsinin ayrı addımlar olmasından yaranır: iki sorğu da stokun 1 olduğunu görüb sifarişi qəbul edə bilər. Həll `UPDATE`-in özündə `Stock >= quantity` şərtini yoxlayıb stoku eyni əməliyyatda azaldır; yalnız bir sorğu sətri yeniləyə bilər. Yenilənən sətirlərin sayı 0-dırsa, stok çatmayıb və sifariş rədd edilir. Stokun azalması və sifarişin yazılması tranzaksiyada saxlanır ki, sifariş yarana bilməsə stok da geri qaytarılsın.

Kod: [RaceCondition.Demo](src/RaceCondition.Demo) · Testlər: [RaceCondition.Tests](tests/RaceCondition.Tests)

### 03. Təkrar ödəniş sorğuları

Ödəniş uğurla icra olunsa da cavab müştəriyə çatmaya bilər. Təkrar sorğunu yeni ödəniş kimi qəbul etsək, iki dəfə pul tutular. Idempotency key bir əməliyyatın təkrar cəhdlərini eyni qeydə bağlayır: payload eynidirsə əvvəlki nəticə qaytarılır, fərqlidirsə sorğu rədd edilir. Paralel təkrarların ayrıca qeyd yaratmaması üçün bazada unikal indeks var; gateway də eyni key-i tanımalıdır, çünki DB tranzaksiyası xarici ödəniş əməliyyatını geri ala bilmir.

Kod: [Idempotency.Api](src/Idempotency.Api) · Testlər: [Idempotency.Tests](tests/Idempotency.Tests)

### 04. Offset və keyset pagination

Offset pagination `Skip/Take` ilə istənilən səhifəyə keçməyə imkan verir, amma dərin səhifədə bazanın çoxlu sətri ötürməsi lazım gəlir. Arada yeni qeydlər əlavə olunarsa, səhifələr arasında təkrar və ya buraxılmış sətirlər də yarana bilər. Keyset pagination son cavabdakı sıralama dəyərlərini cursor kimi qəbul edib onlardan sonrakı nəticələri gətirir; ardıcıl feed üçün daha uyğundur, amma istənilən səhifəyə birbaşa keçid vermir. Eyni tarixli sətirlərin qarışmaması üçün tarixlə yanaşı unikal ID də sıralamada istifadə olunur.

Kod: [Pagination.Api](src/Pagination.Api) · Testlər: [Pagination.Tests](tests/Pagination.Tests)

### 05. Overposting

Entity-ni birbaşa request body-dən qəbul etdikdə müştəri `IsAdmin` kimi serverə aid sahələri də göndərməyə cəhd edə bilər. Buna overposting deyilir. `UpdateProfileRequest` yalnız dəyişdirilməsinə icazə verilən `DisplayName` sahəsini daşıyır; controller istifadəçini bazadan tapıb yalnız həmin dəyəri entity-yə köçürür. Beləliklə, body-yə əlavə edilmiş `IsAdmin` və `Email` sahələri yenilənmir. Bu, authorization-u əvəz etmir: istifadəçinin yalnız öz profilini dəyişməsi ayrıca yoxlanmalıdır.

Kod: [Overposting.Api](src/Overposting.Api) · Testlər: [Overposting.Tests](tests/Overposting.Tests)

## Başlamaq

.NET 10 SDK tələb olunur. Bütün testləri işə salmaq üçün repository kök qovluğunda:

```bash
dotnet restore
dotnet test
```

Nümunələr ayrıca başladılır:

```bash
dotnet run --project src/NPlusOne.Demo
dotnet run --project src/RaceCondition.Demo
dotnet run --project src/Idempotency.Api
dotnet run --project src/Pagination.Api
dotnet run --project src/Overposting.Api
```

API nümunələrini yoxlamaq üçün README-lərdə göstərilən endpoint-lərdən istifadə edin. Tətbiqlər SQLite bazasını ilk başladılmada yaradır; yaradılan `.db` faylları Git-ə əlavə edilmir.

## Layihə quruluşu

```text
src/      Hər mövzu üçün ayrıca demo və ya API
tests/    SQLite in-memory üzərində yoxlamalar
```

Testlər əsas davranışları yoxlayır: SQL əmrlərinin sayı, stok invariantı, eyni idempotency key-in təkrar istifadəsi, səhifələrin davamlılığı və profilin qorunan sahələrinin dəyişməməsi.

## Qeydlər

Nümunələr lokal işlətmək asan olsun deyə SQLite və `EnsureCreated` istifadə edir. Bu, SQL Server və ya PostgreSQL-də performans nəticəsini əvəz etmir. Real tətbiqdə schema dəyişiklikləri üçün migrations, istehsal bazasında isə uyğun inteqrasiya testləri və query plan ölçmələri əlavə olunmalıdır.

Overposting nümunəsi autentifikasiya quruluşunu əhatə etmir. İstehsalda istifadəçinin yalnız öz profilini dəyişə bilməsi authorization qaydası ilə yoxlanmalıdır; istifadəçi ID-sini request-dən etibarlı saymaq olmaz.
