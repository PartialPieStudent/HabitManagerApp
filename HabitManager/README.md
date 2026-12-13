# Ieradumu pārvaldnieks (Habit Manager)

Ieradumu uzskaites lietotne, kas tiek veidota pakāpeniski kursa laikā.

| Mājas darbs | Kas tika pievienots |
|---|---|
| 1 | Domēna modelis, koplietojamie datu modeļi (DTO), testa dati, pārbaude konsoles lietotnē |
| 2 | .NET MAUI lietotne, kas strādā bez servera un glabā datus lokālā JSON failā |
| 3 | REST API (aplikācijas un infrastruktūras slānis, datu glabāšana atmiņā); lietotne tagad strādā caur API |
| 4 | SQL Server datubāze (EF Core): API dati saglabājas arī pēc servera pārstartēšanas |
| 5 | Tīmekļa lietotne (Blazor WebAssembly), kas strādā caur to pašu API kā mobilā lietotne |

## Risinājuma struktūra

```
HabitManager.sln
src/
  Habits.Domain/          entītijas, biznesa noteikumi, testa datu ģenerators
  Habits.Shared/          DTO + API galveņu nosaukumi (kopīgi API, mobilajai un tīmekļa lietotnei)
  Habits.Application/     lietojuma gadījumi (HabitService) + datu glabāšanas abstrakcija (IHabitRepository)
  Habits.Infrastructure/  datu piekļuve: EfHabitRepository (SQL Server, EF Core) un InMemoryHabitRepository
  Habits.Api/             ASP.NET Core Web API ar "plāniem" kontrolieriem
  Habits.Web/             tīmekļa lietotne (Blazor WebAssembly), API klients
  Habits.ConsoleApp/      domēna un testa datu pārbaude konsolē
Habits.Mobile/            .NET MAUI lietotne (MVVM)
tests/
  Habits.Tests/           vienībtesti (xUnit) aplikācijas slānim
database.sql              datubāzes struktūras SQL skripts (rezerves variants, sk. sadaļu "Datubāze")
```

Projekti izmanto **.NET 9**; `Habits.Mobile` — **.NET 10**, jo .NET MAUI atbalsts .NET 9 versijai ir beidzies
(.NET 10 projekts bez problēmām izmanto .NET 9 bibliotēkas).

### Atkarības

```
Habits.Api ──► Habits.Application ──► Habits.Domain
     │                  └───────────► Habits.Shared
     └──► Habits.Infrastructure ──► Habits.Application

Habits.Mobile ──► Habits.Shared (+ Habits.Domain bezsaistes režīmam)
Habits.Web    ──► Habits.Shared (tikai DTO; nav piekļuves domēnam, infrastruktūrai vai datubāzei)
Habits.ConsoleApp ──► Habits.Domain
```

`Habits.Domain` un `Habits.Shared` nav atkarīgi ne no kā (tajos nav UI, API vai datubāzes koda).

### Viena pieprasījuma ceļš

```
Mobilā:    View → ViewModel → IHabitService = ApiHabitService ──┐
Tīmeklis:  Razor lapa → HabitsApiClient ─────────────────────────┴── HTTP/JSON (Shared DTO), X-User-Id ──►
API:       HabitsController → HabitService → IHabitRepository = EfHabitRepository ──EF Core──► SQL Server
                                   │
                                   └── Habit (Domain): visi biznesa noteikumi
```

## Habits.Domain

| Fails | Nozīme |
|---|---|
| `Entities/Habit.cs` | Agregāta sakne: `Create`, `Restore`, `UpdateDetails`, `Archive`, `Activate`, `MarkCompleted`, `UnmarkCompleted`, `IsCompletedOn` |
| `Entities/HabitCompletion.cs` | Izpildes ieraksts; to var izveidot tikai caur `Habit` |
| `ValueObjects/RecurrenceRule.cs` | Grafiks: `Daily()` (katru dienu) vai `Weekly(days)` (noteiktās nedēļas dienās) |
| `TestData/TestDataGenerator.cs` | Testa ieradumi lietotājiem `demo-user-1` un `demo-user-2` |

**Biznesa noteikumi (tiek kontrolēti klasē `Habit`):**

- nosaukums nedrīkst būt tukšs un drīkst saturēt ne vairāk kā 200 rakstzīmes;
- katram ieradumam jāpieder lietotājam (`UserId`);
- arhivētu ieradumu nevar atzīmēt kā izpildītu;
- vienam ieradumam vienā datumā var būt tikai viens izpildes ieraksts;
- nedēļas grafikam jānorāda vismaz viena diena.

Ieradumu un izpildes ierakstu identifikatori ir `Guid`; `UserId` ir teksts (`string`),
lai to vēlāk būtu viegli sasaistīt ar ASP.NET Core Identity.

## Habits.Application

- `Abstractions/IHabitRepository` — datu glabāšanas abstrakcija. 4. mājas darbā tika
  pievienota tikai datubāzes implementācija; aplikācijas slānis, API un mobilā lietotne
  palika nemainīgi, un aplikācijas slānis nav piesaistīts konkrētai datubāzei.
- `Services/HabitService` — lietojuma gadījumi: saraksts, viens ieradums, izveide,
  labošana, arhivēšana/atjaunošana, dzēšana, izpildes atzīmēšana/noņemšana,
  izpildes vēsture. Katra metode saņem pieprasītāja lietotāja ID, tāpēc lietotājs
  redz un maina tikai savus ieradumus.
  Katras komandas shēma: *ielādēt → izsaukt domēna metodi → saglabāt → atgriezt DTO*.
- `Exceptions/HabitNotFoundException` — ieradums neeksistē vai pieder citam lietotājam.
- `Mapping/HabitDtoMappings` — pārveidošana starp domēna objektiem un DTO.

## Habits.Infrastructure

Datu piekļuves kods atrodas tikai šajā slānī (`Persistence/`).

| Fails | Nozīme |
|---|---|
| `EfHabitRepository.cs` | **Pašreizējā implementācija** `IHabitRepository`: SQL Server caur EF Core |
| `HabitsDbContext.cs` | Tabulu, atslēgu, saišu un indeksu apraksts |
| `Entities/HabitEntity.cs`, `Entities/HabitCompletionEntity.cs` | Tabulu rindas (vienkāršas datu klases EF Core vajadzībām) |
| `HabitEntityMapper.cs` | Pārveidošana "datubāzes rinda ⇄ domēna `Habit`" (caur `Habit.Restore`) |
| `DatabaseInitializer.cs` | API palaišanā izveido datubāzi, izpilda migrācijas un pievieno testa datus, ja datubāze ir tukša |
| `Migrations/` | EF Core migrācijas — datubāzes struktūras apraksts |
| `InMemoryHabitRepository.cs` | 3. mājas darba glabātuve atmiņā, saglabāta kā alternatīva |

Domēns nezina neko par datubāzi: EF Core strādā ar atsevišķām `*Entity` klasēm, nevis ar
domēna `Habit`. Tāpēc domēna klasēs nebija jāmaina nekas datubāzes dēļ.

## Habits.Api

Kontrolieri tikai nolasa pieprasījumu, izsauc `HabitService` un atgriež rezultātu.
Kamēr nav autentifikācijas, lietotājs tiek noteikts pēc galvenes **`X-User-Id`**
(`ApiHeaders.UserId` projektā Habits.Shared); pieprasījuma ķermenī nosūtītais `UserId` tiek ignorēts.

| Metode | Ceļš | Nozīme | Atbildes |
|---|---|---|---|
| GET | `/api/habits?includeArchived=false&today=yyyy-MM-dd` | lietotāja ieradumu saraksts | 200 |
| GET | `/api/habits/{id}?today=yyyy-MM-dd` | viens ieradums | 200 / 404 |
| POST | `/api/habits` | izveidot | 201 / 400 |
| PUT | `/api/habits/{id}` | labot | 200 / 400 / 404 |
| POST | `/api/habits/{id}/archive` | arhivēt | 204 / 404 |
| POST | `/api/habits/{id}/restore` | atjaunot no arhīva | 204 / 404 |
| DELETE | `/api/habits/{id}` | dzēst | 204 / 404 |
| GET | `/api/habits/{id}/completions` | izpildes vēsture | 200 / 404 |
| POST | `/api/habits/{id}/completions` | atzīmēt datumu kā izpildītu | 201 / 404 / 409 |
| DELETE | `/api/habits/{id}/completions/{yyyy-MM-dd}` | noņemt izpildes ierakstu | 204 / 404 |

### CORS

Tīmekļa lietotne darbojas pārlūkā citā adresē (`http://localhost:5090`) nekā API
(`http://localhost:5080`), tāpēc API tai skaidri atļauj pieprasījumus (CORS politika `WebApp`).
Atļautās adreses ir `Habits.Api/appsettings.json` → `Cors:AllowedOrigins`; tiek atļauta tikai
tīmekļa lietotnes adrese (nevis "visi"), visas metodes un galvenes (vajadzīgs `X-User-Id`).
Mobilajai lietotnei CORS nav vajadzīgs — tas ir tikai pārlūku noteikums.

### Datumi un laika zonas

- **Laika momenti** (`CreatedAt`, `UpdatedAt`) tiek glabāti kā `DateTimeOffset` UTC laikā
  un lietotnē tiek parādīti lietotāja vietējā laikā.
- **Izpildes datums** ir `DateOnly` — kalendāra diena no lietotāja skatpunkta; to vienmēr izvēlas klients.
- **"Šodiena"** (lauks `IsCompletedToday`) tiek aprēķināta pēc klienta nosūtītā parametra
  `today`, nevis pēc servera pulksteņa. Tā lietotājs citā laika zonā neredz kļūdu par vienu
  dienu. Ja parametrs nav norādīts (piem., manuāls pieprasījums), tiek izmantots šodienas datums UTC.

### Kļūdas

Visas kļūdas tiek atgrieztas **ProblemDetails** formātā (`title` + saprotams `detail`),
un tās apstrādā viens globāls apstrādātājs `ErrorHandling/ApiExceptionHandler` —
kontrolieros nav try/catch bloku.

| Situācija | Statuss | Avots |
|---|---|---|
| Ieradums neeksistē | 404 | `HabitNotFoundException` |
| Nederīgs nosaukums vai dati, nav lietotāja galvenes | 400 | `ArgumentException` no domēna vai pieprasījuma validācija |
| Arhivēta ieraduma atzīmēšana, atkārtots datums | 409 | `InvalidOperationException` no domēna vai datubāzes unikālā indeksa pārkāpums |
| Jebkura neparedzēta kļūda | 500 | tiek žurnalēta; klientam iekšējās detaļas netiek rādītas |

Failā `Habits.Api.http` ir sagatavoti pieprasījumi katram endpointam un katrai
kļūdas situācijai (tos var palaist tieši no Visual Studio).

## Datubāze

**SQL Server LocalDB** (`(localdb)\MSSQLLocalDB`) — tas pats SQL Server, ko iesaka uzdevums,
bet bez atsevišķas servera instalācijas; tas tiek uzstādīts kopā ar Visual Studio
(darba slodze "ASP.NET un tīmekļa izstrāde"). Savienojuma virkne: `Habits.Api/appsettings.json`
(`ConnectionStrings:HabitsDb`). Tiek izmantota Windows autentifikācija, tāpēc repozitorijā nav paroļu.

### Tabulas

```
Habits                                   HabitCompletions
───────────────────────────────          ─────────────────────────────────
Id           uniqueidentifier  PK        Id        uniqueidentifier  PK
UserId       nvarchar(450)     indekss   HabitId   uniqueidentifier  FK → Habits.Id (kaskādes dzēšana)
Title        nvarchar(200)               Date      date
Description  nvarchar(max)  NULL         UNIQUE (HabitId, Date)
IsActive     bit               (statuss: aktīvs / arhivēts)
Frequency    nvarchar(20)      ("Daily" / "Weekly")
DaysOfWeek   nvarchar(100)     ("Monday,Wednesday,Friday")
CreatedAt    datetimeoffset
UpdatedAt    datetimeoffset
```

### Datu integritāte

- **Saite** ieradums → izpildes ieraksti ir ārējā atslēga `HabitId`; dzēšot ieradumu,
  datubāze pati izdzēš tā izpildes ierakstus (nav "bāreņu" rindu).
- **Vienā datumā viens ieraksts** tiek kontrolēts divos līmeņos:
  1. aplikācijas līmenī — domēna noteikums `Habit.MarkCompleted` (atbilde 409);
  2. datubāzes līmenī — unikālais indekss `UX_HabitCompletions_HabitId_Date`. Tas strādā
     arī tad, ja divi pieprasījumi pienāk vienlaikus; `EfHabitRepository` šo kļūdu
     (SQL 2601/2627) pārvērš tajā pašā atbildē 409.
- Nosaukuma garums (200) kolonnā ņemts no tās pašas konstantes `Habit.MaxTitleLength`, ko izmanto domēns.

### Datubāzes izveide citā datorā

Nekas nav jādara manuāli: palaižot `Habits.Api`, `DatabaseInitializer` pats izveido datubāzi
`HabitManager`, izpilda visas migrācijas un pievieno testa datus, ja datubāze ir tukša.
Esošā datubāze saglabā savus datus.

Prasības: Visual Studio ar SQL Server LocalDB (pārbaude: komanda `sqllocaldb info`
parāda `MSSQLLocalDB`).

Rezerves varianti:

- manuāli izpildīt migrācijas (Package Manager Console):
  `Update-Database -Project Habits.Infrastructure -StartupProject Habits.Api`
- izpildīt SQL skriptu `database.sql` (izveidots ar `Script-Migration -Idempotent`) jebkurā SQL Server.

Datubāzes saturu var apskatīt: **Skats → SQL Server objektu pārlūks** →
`(localdb)\MSSQLLocalDB` → `HabitManager` → tabulas.

### Glabātuves pārslēgšana

`Habits.Api/appsettings.json`: `"Storage": "SqlServer"` (noklusējums) vai `"InMemory"`
(3. mājas darba glabātuve atmiņā). Pārslēgšanās maina tikai `IHabitRepository` implementāciju.

## Habits.Mobile

### Funkcijas

| Funkcija | Kur |
|---|---|
| Ieradumu saraksts, šodien izpildītie | `HabitsPage` — "Šodien izpildīti: X no Y", atzīmēšana katram ieradumam, reakcija uz peles kursoru un nospiešanu, poga "↻ Atjaunot" |
| Ieraduma izveide | "+ Jauns" → `HabitEditPage` |
| Ieraduma detaļas un izpildes vēsture | nospiežot uz ieraduma → `HabitDetailPage` |
| Labošana | "Labot" detaļu lapā |
| Arhivēšana / atjaunošana | poga detaļu lapā; sarakstā var parādīt arī arhivētos |
| Konkrēta datuma atzīmēšana | datuma izvēle detaļu lapā |
| Dzēšana | "Dzēst" detaļu lapā (ar apstiprinājumu) |

### Arhitektūra (MVVM)

- **Views/** — XAML lapas; code-behind tikai piesaista view model, nodod `OnAppearing`
  un atskaņo kartītes animāciju.
- **ViewModels/** — ekrānu loģika (CommunityToolkit.Mvvm); atkarīgi tikai no saskarnēm.
- **Services/**
  - `IHabitService` — viss, ko lietotāja saskarne var darīt ar ieradumiem, izmantojot Shared DTO.
  - `Api/ApiHabitService` — **pašreizējā implementācija**: HTTP pieprasījumi uz Habits.Api.
    Tīkla kļūdas tiek parādītas kā "Serveris nav sasniedzams", API kļūdas — ar servera
    ProblemDetails tekstu. Katram pieprasījumam tiek nosūtīta lietotāja šodienas datuma vērtība.
  - `LocalHabitService` — 2. mājas darba bezsaistes implementācija (lokāls JSON fails),
    saglabāta kā alternatīva.
  - `ICurrentUserService` / `DemoUserService` — pašreizējais lietotājs (`demo-user-1`),
    kas tiek nosūtīts uz API galvenē `X-User-Id`.
  - `IDialogService`, `INavigationService` — paziņojumi un navigācija, lai view model
    nebūtu tieši atkarīgi no lapām.

Pārslēgšanās starp API un bezsaistes režīmu ir viena reģistrācija failā `MauiProgram.cs`.
API adrese atrodas failā `Services/Api/ApiSettings.cs`
(`http://localhost:5080/`, Android emulatoram: `http://10.0.2.2:5080/`).

## Habits.Web

Tīmekļa lietotne uz **Blazor WebAssembly**: C# kods darbojas pārlūkā un, tāpat kā mobilā
lietotne, ir **API klients**. Projektam ir atsauce tikai uz `Habits.Shared` (DTO), tāpēc tas
fiziski nevar piekļūt datubāzei, apejot API.

Kāpēc Blazor WebAssembly:

- tā pati arhitektūra kā mobilajai lietotnei — atsevišķs klients, kas strādā tikai caur API;
- tas pats C# un tie paši koplietojamie DTO, bez JavaScript;
- kods izpildās pārlūkā, tāpēc `DateTime.Now` ir **lietotāja** laiks — "šodiena" tiek
  noteikta pareizi (sk. "Datumi un laika zonas").

### Funkcijas

| Funkcija | Kur |
|---|---|
| Ieradumu saraksts | `/` (`Pages/Home.razor`) |
| Šodien izpildītie | `/` — "Šodien izpildīti: X no Y", progresa josla, "✓ Izpildīts" pie ieraduma |
| Atzīmēt kā izpildītu | `/` — poga "Atzīmēt" (šodien); detaļu lapā — jebkurš datums |
| Jauns ieradums | "+ Jauns ieradums" → `/habits/new` (`Pages/HabitEdit.razor`) |
| Ieraduma detaļas un izpildes vēsture | klikšķis uz kartītes → `/habits/{id}` (`Pages/HabitDetail.razor`) |
| Labošana | "Labot" → `/habits/{id}/edit` |
| Arhivēšana / atjaunošana, dzēšana | pogas detaļu lapā (ar apstiprinājumu) |

### Lietotāja pieredze

| Prasība | Risinājums |
|---|---|
| Ielādes stāvoklis | `Components/LoadingIndicator` ("Ielādē…"), spinneris pogās "↻ Atjaunot" un "Saglabāt"; darbības laikā pogas ir bloķētas |
| Kļūda, ja API nav pieejams | `HabitsApiClient` tīkla kļūdu pārvērš ziņojumā "Serveris nav sasniedzams…"; `Components/ErrorMessage` to parāda ar pogu "Mēģināt vēlreiz". API kļūdas (400/404/409) tiek rādītas ar servera ProblemDetails tekstu |
| Apstiprinājums pēc darbības | `Components/Toast` + `Services/Notifier` — zaļš paziņojums ("Ieradums izveidots", "Izpildīts šodien: …"), saraksts/detaļas uzreiz tiek pārlādētas; arhivēšana un dzēšana prasa apstiprinājumu |
| Navigācija | sānu izvēlne, "← Atpakaļ" iekšējās lapās, klikšķis uz kartītes |

Formā tukšs vai pārāk garš nosaukums tiek pamanīts uzreiz pārlūkā (DataAnnotations), bet
īstie noteikumi joprojām tiek pārbaudīti API/domēnā (piem., nedēļas grafiks bez dienām).

### Struktūra

- `Services/HabitsApiClient` — visi HTTP pieprasījumi uz API ar Shared DTO, galveni `X-User-Id`
  un klienta datumu `today`; kļūdas → `ApiException` / `ApiUnavailableException`.
- `Services/CurrentUser` — pagaidu lietotājs `demo-user-1` (tas pats, kas mobilajā lietotnē).
- `Services/ScheduleText` — grafika teksts ("Katru dienu", "Nedēļā: Pr, Tr").
- API adrese: `wwwroot/appsettings.json` → `ApiBaseUrl`.

### Saistība ar mobilo lietotni

Abas lietotnes izmanto **vienu un to pašu API** un to pašu lietotāju, tāpēc ieradums, kas
izveidots mobilajā lietotnē, pēc pārlādes ("↻ Atjaunot") ir redzams tīmekļa lietotnē, un otrādi.

## Palaišana

1. Risinājums → **Konfigurēt startēšanas projektus…** → *Vairāki startēšanas projekti*:
   `Habits.Api` = Sākt (pirmais), `Habits.Web` = Sākt, `Habits.Mobile` = Sākt (pēc vajadzības).
2. Projektam `Habits.Mobile` izvēlēties **Windows Machine** (vai Android emulatoru).
3. **Atkļūdošana → Sākt bez atkļūdošanas** (Ctrl+F5).

| Projekts | Adrese |
|---|---|
| `Habits.Api` | `http://localhost:5080` |
| `Habits.Web` | `http://localhost:5090` (atveras pārlūkā) |

Pirmajā palaišanā API izveido datubāzi (sk. sadaļu "Datubāze"), tāpēc palaišana aizņem dažas sekundes ilgāk.
Ja lietotne atveras ātrāk, nekā API ir gatavs, pietiek nospiest "↻ Atjaunot".

Katram projektam atveras sava konsole. **API apturēšana** (piem., lai pārbaudītu kļūdas
paziņojumu): aizvērt konsoli ar `http://localhost:5080`. Konsole ar `5090` ir tīmekļa
lietotnes serveris — to aizverot, pārlūks lapu vairs nevar ielādēt.
API var palaist arī atsevišķi: `dotnet run --project src/Habits.Api` (apturēt ar Ctrl+C).

**Testa datu atjaunošana:** apturēt API, dzēst datubāzi `HabitManager`
(SQL Server objektu pārlūks → dzēst, atzīmējot "Aizvērt esošos savienojumus") un palaist API —
datubāze tiek izveidota no jauna ar testa datiem.

Vienībtesti: **Tests → Testu pārlūks → Palaist visus testus**.

Tikai konsoles pārbaude: iestatīt `Habits.ConsoleApp` kā startēšanas projektu un palaist.
