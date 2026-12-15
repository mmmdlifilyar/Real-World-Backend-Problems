# Real-World Backend Problems

C# və ASP.NET Core ilə backend-də rast gəlinən problemləri kiçik nümunələr üzərində araşdırıram. Hər nümunədə problemin necə yarandığı, həllin kodda necə göründüyü və testlə necə yoxlandığı göstərilir.

Hazırda repository-də EF Core, relational verilənlər bazaları və API dizaynı ilə bağlı beş mövzu var.

## Mövzular

### 01. N+1 sorğuları

Sifarişlər siyahısında hər sifariş üçün müştəri məlumatını ayrıca sorğulamaq verilənlər bazasına əlavə gediş-gəlişlər yaradır. Nümunədə bu yanaşma DTO proyeksiyası ilə müqayisə olunur: üç sifariş üçün problemli variant 4 SQL əmri, proyeksiya isə 1 SQL əmri icra edir.

Kod: [NPlusOne.Demo](src/NPlusOne.Demo) · Testlər: [NPlusOne.Tests](tests/NPlusOne.Tests)

### 02. Stok yenilənməsində race condition

Son məhsula eyni vaxtda iki sifariş gələndə hər iki sorğu köhnə stok dəyərini oxuyub sifarişi qəbul edə bilər. Həll stok yoxlamasını və azaltmanı şərtli atomik `UPDATE` ilə edir; sifariş yazılması uğursuz olsa, stok dəyişikliyi tranzaksiyada geri qaytarılır.

Kod: [RaceCondition.Demo](src/RaceCondition.Demo) · Testlər: [RaceCondition.Tests](tests/RaceCondition.Tests)

### 03. Təkrar ödəniş sorğuları

Cavab şəbəkədə itəndə müştəri eyni ödənişi yenidən göndərə bilər. API idempotency key-i bazada unikal saxlayır, eyni key ilə gələn məlumatı yoxlayır və əvvəlki nəticəni qaytarır. Gateway-in də həmin açarı dəstəkləməsi vacibdir; yalnız DB tranzaksiyası xarici ödənişi qorumaq üçün kifayət etmir.

Kod: [Idempotency.Api](src/Idempotency.Api) · Testlər: [Idempotency.Tests](tests/Idempotency.Tests)

### 04. Offset və keyset pagination

Offset pagination səhifə nömrəsi ilə keçidi, keyset pagination isə son görülmüş elementdən davam etməyi göstərir. Hər iki variantda sıralama sabitdir; eyni tarixli qeydlər üçün ID əlavə sıralama açarı kimi istifadə olunur.

Kod: [Pagination.Api](src/Pagination.Api) · Testlər: [Pagination.Tests](tests/Pagination.Tests)

### 05. Overposting

Profil endpoint-i entity-ni birbaşa request body-dən qəbul etmir. `UpdateProfileRequest` yalnız dəyişdirilə bilən `DisplayName` sahəsini daşıyır və controller yüklənmiş entity-də yalnız həmin sahəni yeniləyir. Beləliklə, body-yə əlavə edilmiş `IsAdmin` və `Email` kimi sahələr modelə tətbiq olunmur.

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
