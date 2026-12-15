# Real-World Backend Problems

C# və ASP.NET Core ilə backend-də rast gəlinən problemləri kiçik nümunələr üzərində araşdırıram. Hər nümunədə problemin necə yarandığı, həllin kodda necə göründüyü və testlə necə yoxlandığı göstərilir.

Hazırda repository-də EF Core, relational verilənlər bazaları və API dizaynı ilə bağlı beş mövzu var.

## Mövzular

### 01. N+1 sorğuları

Sifarişləri aldıqdan sonra dövrün içində hər sifarişin müştərisini ayrıca sorğulasaq, sorğu sayı sifariş sayı ilə birlikdə artır: N sifariş üçün 1 + N sorğu. Məsələn, 100 sifariş 101 dəfə bazaya müraciət edə bilər. Bu yanaşma kiçik dataset-də hiss olunmaya bilər, amma sifariş sayı və verilənlər bazasına olan gecikmə artdıqca endpoint-in cavab vaxtını uzadır.\n\nDTO proyeksiyasında lazım olan sifariş və müştəri sahələrini bir LINQ sorğusunda seçirik. EF Core bu ifadəni SQL-ə çevirir və yalnız API cavabında istifadə olunan sütunları gətirir; bütün entity qrafını yaddaşa yükləməyə ehtiyac qalmır. Nümunədə üç sifariş üçün problemli variant 4 SQL əmri, proyeksiya isə 1 SQL əmri icra edir. Testlər bu fərqi SQL interceptor ilə sayır.

Kod: [NPlusOne.Demo](src/NPlusOne.Demo) · Testlər: [NPlusOne.Tests](tests/NPlusOne.Tests)

### 02. Stok yenilənməsində race condition

Problem stokun oxunması ilə yenilənməsinin ayrı addımlar olmasından yaranır. Birinci sorğu stoku yaddaşa oxuyandan sonra digər sorğu da eyni dəyəri oxuya bilər; hər ikisi yoxlamadan keçib sifariş yaratmağa çalışır. Bu, klassik read-modify-write yarışıdır.\n\nHəll `UPDATE`-in özündə `Stock >= quantity` şərtini yoxlayıb stoku eyni əməliyyatda azaldır. Verilənlər bazası bu əməliyyatı atomik icra etdiyinə görə yalnız uyğun olan ilk sorğu sətri yeniləyir. Yenilənən sətirlərin sayı 0-dırsa, məhsul yoxdur və ya stok çatmayıb. Stokun azalması və sifarişin yazılması tranzaksiyada saxlanır ki, sifariş yarana bilməsə stok dəyişikliyi də geri qaytarılsın. Testlər paralel sorğuların hamısının eyni son stoku istifadə etməsinin qarşısını yoxlayır.

Kod: [RaceCondition.Demo](src/RaceCondition.Demo) · Testlər: [RaceCondition.Tests](tests/RaceCondition.Tests)

### 03. Təkrar ödəniş sorğuları

Ödəniş uğurla icra olunsa da cavab müştəriyə çatmaya bilər. Müştəri timeout-u uğursuz ödəniş kimi qəbul edib sorğunu yenidən göndərərsə, idempotency olmayan API ikinci dəfə pul tuta bilər. Idempotency key hər biznes əməliyyatına verilən sabit açardır; müştəri retry edəndə yeni açar yaratmamalıdır.\n\nAPI `(CustomerId, IdempotencyKey)` kombinasiyasını unikal saxlayır. Eyni açar və eyni məbləğ/valyuta gələndə saxlanmış nəticə qaytarılır, fərqli payload gələndə `409 Conflict` verilir. İlk cəhd `Pending` qalıbsa, eyni key ilə davam etdirmək mümkündür. Bazadakı unikal indeks paralel təkrarların eyni qeydi yaratmasını qoruyur, amma xarici ödənişi atomik etmir: gateway də idempotency key-i qəbul etməli və təkrarlanan çağırışda əvvəlki əməliyyatın nəticəsini qaytarmalıdır.

Kod: [Idempotency.Api](src/Idempotency.Api) · Testlər: [Idempotency.Tests](tests/Idempotency.Tests)

### 04. Offset və keyset pagination

Offset pagination səhifə nömrəsi ilə işlədiyi üçün istifadəçi məsələn 8-ci səhifəyə birbaşa keçə bilər. Bunun əvəzində `Skip` dəyəri böyüdükcə baza əvvəlki sətirləri tapıb ötürməli olur. Səhifələrə baxış zamanı yeni sətirlər daxil edilərsə, offset mövqeləri dəyişib nəticədə bəzi elementlər təkrarlana və ya buraxıla bilər.\n\nKeyset pagination son cavabdakı sıralama dəyərlərini cursor kimi qəbul edir və həmin nöqtədən sonrakı qeydləri axtarır. Bu, uzun siyahıda ardıcıl irəli hərəkət və yeni qeydlərin daxil olduğu feed üçün daha münasibdir, amma ixtiyari səhifəyə keçid vermir. Sıralama sabit olmalıdır: burada tarixlə yanaşı unikal ID istifadə edilir ki, eyni tarixli qeydlər də birmənalı düzülə bilsin. Sıralama sütunlarına uyğun indeks bu sorğuların səmərəliliyinə kömək edir.

Kod: [Pagination.Api](src/Pagination.Api) · Testlər: [Pagination.Tests](tests/Pagination.Tests)

### 05. Overposting

Entity-ni birbaşa request body-dən qəbul etdikdə model binder JSON-dakı uyğun property-ləri entity-yə yaza bilər. Müştəri `IsAdmin`, `CreatedAtUtc` və ya başqa daxili sahələri də göndərə bilər; həssas sahələrin dəyişməsi overposting riskidir.\n\n`UpdateProfileRequest` ayrıca giriş modelidir və yalnız istifadəçinin dəyişməsinə icazə verilən `DisplayName` sahəsini saxlayır. Controller mövcud entity-ni bazadan yükləyir və request-dən gələn dəyəri açıq şəkildə həmin property-yə köçürür. Beləliklə, request-də əlavə göndərilən sahələr DB entity-sinə tətbiq olunmur. Entity-ni `db.Update(request)` ilə yeniləmək bu qorumanı poza bilər, çünki EF bütün sahələri dəyişmiş kimi işarələyə bilər. DTO overposting-in qarşısını alır, amma authorization-u əvəz etmir: istifadəçinin yalnız öz profilinə müraciət etdiyini ayrıca yoxlamaq lazımdır.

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
