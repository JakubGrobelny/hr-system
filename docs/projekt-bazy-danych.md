# 3.1. Projekt bazy danych

Treść tego pliku odpowiada rozdziałowi 3.1 dokumentacji projektu (`dokumentacja.docx`). Opisuje bazę
danych w stanie po drugim etapie (19.12.2026): strukturę organizacyjną, projekty, ewidencję czasu
pracy z akceptacją timesheetów, okresy rozliczeniowe, nieobecności, zastępstwa i powiadomienia.
Diagramy są zapisane w języku Mermaid: GitHub wyświetla je bezpośrednio, a do dokumentu można je
wyeksportować jako obraz, np. narzędziem Mermaid CLI.

Baza danych działa w systemie PostgreSQL 17. Schemat powstaje z modelu Entity Framework Core
(podejście *code-first*) jako ciąg migracji w `backend/src/HrSystem.Infrastructure/Persistence/Migrations`.
Elementy, których EF Core nie potrafi wyrazić (ograniczenia wykluczające, funkcje, wyzwalacze, widok),
są dopisane w migracjach ręcznie, w SQL. Aplikacja stosuje brakujące migracje przy starcie, więc
każda instalacja ma ten sam, wersjonowany schemat.

## 3.1.1. Analiza rzeczywistości i uproszczony model konceptualny

### Opis wycinka rzeczywistości

Firma usługowa (jedna organizacja na instalację) zatrudnia **pracowników**. Każdy pracownik należy
co najwyżej do jednego **zespołu**, zajmuje co najwyżej jedno **stanowisko** i może mieć
bezpośredniego **przełożonego**, który też jest pracownikiem. Przełożeni tworzą hierarchię
(drzewo). Pracownik ma datę zatrudnienia, opcjonalnie datę jego zakończenia, oraz **wymiar czasu
pracy** (ułamek etatu). Ma też dane potrzebne do naliczania urlopu: staż u poprzednich pracodawców
i informację, czy to jego pierwsza praca. Pracownik może mieć **konto użytkownika** z jedną lub
kilkoma **rolami** (pracownik, przełożony, HR, administrator).

Firma realizuje **projekty** dla **klientów**. Projekt ma właściciela (pracownika) i **członków**.
Projekt jest aktywny, zamknięty albo zarchiwizowany.

Pracownik rejestruje **wpisy czasu pracy**: odcinki czasu w jednym dniu, przypisane do projektu,
którego jest członkiem. Wpis bez końca to działający stoper. Tygodniowe wpisy pracownik wysyła do
zatwierdzenia jako **timesheet**. Przełożony (albo jego zastępca) zatwierdza go albo odrzuca
z komentarzem, a każda zmiana statusu trafia do **historii timesheetu**.

Pracownik składa **wnioski o nieobecność** określonego rodzaju (urlop wypoczynkowy, na żądanie,
okolicznościowy, bezpłatny, opieka nad dzieckiem, zwolnienie lekarskie) na okres w obrębie jednego
roku. Przełożony wniosek akceptuje albo odrzuca, a pracownik może go wycofać. Limit urlopu nie jest
przechowywany: wynika z danych zatrudnienia i przepisów Kodeksu pracy. Dział HR może go zmienić
**korektą limitu urlopowego**, która jest opatrzona uzasadnieniem.

Przełożony może wyznaczyć **zastępcę** na określony okres; zastępca w tym czasie zatwierdza
timesheety i wnioski zamiast niego. O zdarzeniach wymagających działania (wysłany timesheet, nowy
wniosek, decyzja, zastępstwo) system informuje **powiadomieniami**. Administrator **zamyka okresy
rozliczeniowe** (miesiące): dane zamkniętego miesiąca nie mogą się już zmienić.

### Encje

| Encja | Znaczenie | Najważniejsze atrybuty |
|-------|-----------|------------------------|
| Pracownik | osoba zatrudniona w firmie | imię, nazwisko, e-mail, data zatrudnienia i jego zakończenia, wymiar etatu, staż wcześniejszy, pierwsza praca |
| Konto użytkownika | dane logowania pracownika | login, skrót hasła, blokada konta |
| Rola | zakres uprawnień | nazwa (Employee, Manager, Hr, Admin) |
| Zespół | jednostka organizacyjna | nazwa, opis |
| Stanowisko | funkcja w firmie | nazwa |
| Klient | zleceniodawca projektów | nazwa |
| Projekt | praca dla klienta, do której raportuje się czas | nazwa, opis, status, daty zamknięcia i archiwizacji |
| Wpis czasu pracy | odcinek pracy w projekcie | opis, początek, koniec |
| Timesheet | tygodniowe zestawienie wpisów wysłane do akceptacji | tydzień, status, decyzja |
| Zmiana statusu timesheetu | historia timesheetu | status, kto, kiedy, komentarz |
| Wniosek o nieobecność | wniosek pracownika o nieobecność | rodzaj, okres, dni i godziny robocze, status, decyzja |
| Korekta limitu urlopowego | ręczna zmiana limitu przez HR | rok, liczba minut, uzasadnienie |
| Zastępstwo | przekazanie uprawnień przełożonego na okres | okres, odwołanie |
| Powiadomienie | informacja dla użytkownika o zdarzeniu | rodzaj, kiedy, przeczytane |
| Zamknięty okres rozliczeniowy | miesiąc, którego dane są ostateczne | miesiąc, kto i kiedy zamknął |

### Związki

- Pracownik należy do 0..1 zespołu i zajmuje 0..1 stanowisko; zespół i stanowisko mają dowolnie
  wielu pracowników.
- Pracownik ma 0..1 przełożonego; przełożony ma dowolnie wielu podwładnych (związek rekurencyjny,
  bez cykli).
- Pracownik ma 0..1 konto; konto należy do dokładnie jednego pracownika. Konto ma wiele ról,
  rola wiele kont (M:N).
- Klient ma wiele projektów; projekt ma dokładnie jednego klienta i jednego właściciela.
- Projekt ma wielu członków, pracownik jest członkiem wielu projektów (M:N z datą dodania).
- Wpis czasu pracy należy do dokładnie jednego pracownika i jednego projektu.
- Pracownik ma co najwyżej jeden timesheet na tydzień; timesheet ma co najmniej jedną zmianę
  statusu (wysłanie) i 0..1 osobę, która zdecydowała ostatnio.
- Wniosek o nieobecność należy do pracownika; decyduje o nim 0..1 inny pracownik.
- Korekta limitu dotyczy pracownika i ma autora (pracownika HR).
- Zastępstwo łączy zastępowanego, zastępcę i autora; odwołane ma też osobę odwołującą.
- Powiadomienie ma odbiorcę i sprawcę zdarzenia oraz dotyczy dokładnie jednego timesheetu,
  wniosku albo zastępstwa (zależnie od rodzaju).
- Zamknięty okres ma osobę, która go zamknęła.

```mermaid
erDiagram
    ZESPOL |o--o{ PRACOWNIK : "należy do"
    STANOWISKO |o--o{ PRACOWNIK : "zajmuje"
    PRACOWNIK |o--o{ PRACOWNIK : "jest przełożonym"
    PRACOWNIK ||--o| KONTO : "loguje się"
    KONTO }o--o{ ROLA : "ma"
    KLIENT ||--o{ PROJEKT : "zleca"
    PRACOWNIK ||--o{ PROJEKT : "jest właścicielem"
    PRACOWNIK }o--o{ PROJEKT : "jest członkiem"
    PRACOWNIK ||--o{ WPIS_CZASU_PRACY : "rejestruje"
    PROJEKT ||--o{ WPIS_CZASU_PRACY : "obejmuje"
    PRACOWNIK ||--o{ TIMESHEET : "wysyła"
    TIMESHEET ||--|{ ZMIANA_STATUSU : "ma historię"
    PRACOWNIK ||--o{ WNIOSEK_O_NIEOBECNOSC : "składa"
    PRACOWNIK ||--o{ KOREKTA_LIMITU : "dotyczy"
    PRACOWNIK ||--o{ ZASTEPSTWO : "wyznacza zastępcę"
    PRACOWNIK ||--o{ ZASTEPSTWO : "zastępuje"
    PRACOWNIK ||--o{ POWIADOMIENIE : "otrzymuje"
    TIMESHEET |o--o{ POWIADOMIENIE : "dotyczy"
    WNIOSEK_O_NIEOBECNOSC |o--o{ POWIADOMIENIE : "dotyczy"
    ZASTEPSTWO |o--o{ POWIADOMIENIE : "dotyczy"
    PRACOWNIK ||--o{ ZAMKNIETY_OKRES : "zamyka"
```

*Rysunek: uproszczony model konceptualny (związki „kto zdecydował” i „kto utworzył” pominięto).*

### Dane wyliczane zamiast przechowywanych

Część informacji wynika z innych danych i z przepisów, dlatego nie jest przechowywana: nie może
wtedy stać się niespójna. Wylicza ją biblioteka `HrSystem.LaborLaw` (F#) albo widok bazy danych.

- **Dni świąteczne** w Polsce: stałe daty oraz święta ruchome liczone od daty Wielkanocy.
- **Wymiar czasu pracy** w okresie (norma godzin) i liczba dni roboczych.
- **Limit urlopu wypoczynkowego** (20 lub 26 dni zależnie od stażu, proporcjonalnie do okresu
  zatrudnienia i etatu, narastająco w pierwszej pracy) i **saldo urlopu**. Wynikają one z danych
  pracownika, zaakceptowanych wniosków i korekt HR.
- **Suma godzin w tygodniu**, czyli widok `weekly_work_time` nad wpisami czasu pracy.
- **Uprawnienia do akceptacji** (bezpośredni przełożony, aktywny zastępca, HR dla osób bez
  przełożonego) wynikają ze struktury organizacyjnej i zastępstw w danym dniu.

### Elementy planowane

Trzeci etap (16.01.2027) rozszerzy model o historię zatrudnienia (zmiany stanowiska, zespołu,
przełożonego, formy zatrudnienia, etatu i wynagrodzenia z datami obowiązywania), cykle ocen
pracowniczych (samoocena i ocena przełożonego) oraz dziennik audytu. Nowe encje będą powiązane
z encją Pracownik tak samo jak obecne: kluczami obcymi bez usuwania kaskadowego.

## 3.1.2. Model logiczny i normalizacja

### Przekształcenie modelu konceptualnego

Model relacyjny powstał z modelu konceptualnego według następujących reguł:

- Każda encja jest relacją z kluczem głównym `id`. Klucz to sztuczny identyfikator UUID nadawany
  przez aplikację (uzasadnienie w 3.1.3).
- Związek 1:N to klucz obcy po stronie „wiele” (np. `employees.team_id`, `projects.client_id`).
  Opcjonalność związku wyraża dopuszczenie wartości NULL.
- Związek rekurencyjny przełożony–podwładny to klucz obcy `employees.manager_id` do tej samej
  tabeli. Brak cykli zapewnia wyzwalacz (3.1.4).
- Związek 1:1 (pracownik–konto) to klucz obcy `users.employee_id` z ograniczeniem unikalności.
- Związki M:N to tabele asocjacyjne z kluczem złożonym: `project_members (project_id, employee_id)`
  z atrybutem `added_at` oraz `user_roles (user_id, role_id)`.
- Powiadomienie dotyczy jednego z trzech rodzajów obiektów. Zamiast pary (rodzaj obiektu, id), na
  której nie da się założyć klucza obcego, tabela ma trzy opcjonalne klucze obce: `timesheet_id`,
  `absence_request_id` i `deputy_assignment_id`. Ograniczenie CHECK wymaga, by wypełniony był
  dokładnie ten, który odpowiada rodzajowi powiadomienia.
- Statusy i rodzaje to typy wyliczeniowe PostgreSQL, a nie tabele słownikowe. Ich zbiór wartości
  jest częścią logiki aplikacji, więc zmienia się tylko razem z kodem (w migracji).

Tabele kont i ról (`users`, `roles`, `user_roles` oraz pomocnicze `user_claims`, `user_logins`,
`user_tokens`, `role_claims`) mają strukturę narzuconą przez ASP.NET Core Identity. Na diagramie
pominięto ich kolumny techniczne.

```mermaid
erDiagram
    teams {
        uuid id PK
        varchar name UK
        varchar description
        timestamptz created_at
        timestamptz updated_at
    }
    positions {
        uuid id PK
        varchar name UK
        timestamptz created_at
        timestamptz updated_at
    }
    employees {
        uuid id PK
        varchar first_name
        varchar last_name
        varchar email UK
        date hire_date
        date employment_end_date
        uuid team_id FK
        uuid position_id FK
        uuid manager_id FK
        int prior_seniority_months
        bool is_first_job
        int working_time_numerator
        int working_time_denominator
        timestamptz created_at
        timestamptz updated_at
    }
    users {
        uuid id PK
        uuid employee_id FK, UK
        varchar user_name UK
        varchar email
        text password_hash
        text security_stamp
        timestamptz lockout_end
        int access_failed_count
    }
    roles {
        uuid id PK
        varchar name UK
    }
    user_roles {
        uuid user_id PK, FK
        uuid role_id PK, FK
    }
    clients {
        uuid id PK
        varchar name UK
        timestamptz created_at
        timestamptz updated_at
    }
    projects {
        uuid id PK
        uuid client_id FK
        uuid owner_id FK
        varchar name
        varchar description
        project_status status
        timestamptz closed_at
        timestamptz archived_at
        timestamptz created_at
        timestamptz updated_at
    }
    project_members {
        uuid project_id PK, FK
        uuid employee_id PK, FK
        timestamptz added_at
    }
    time_entries {
        uuid id PK
        uuid employee_id FK
        uuid project_id FK
        varchar description
        timestamptz started_at
        timestamptz ended_at
        date work_date "generowana"
        timestamptz created_at
        timestamptz updated_at
    }
    timesheets {
        uuid id PK
        uuid employee_id FK
        date week_start
        timesheet_status status
        timestamptz submitted_at
        timestamptz decided_at
        uuid decided_by_id FK
        varchar decision_comment
        timestamptz created_at
        timestamptz updated_at
    }
    timesheet_history {
        bigint id PK
        uuid timesheet_id FK
        timesheet_status status
        timestamptz changed_at
        uuid changed_by_id FK
        varchar comment
    }
    absence_requests {
        uuid id PK
        uuid employee_id FK
        absence_type type
        date start_date
        date end_date
        int working_days
        int working_minutes
        varchar comment
        absence_request_status status
        timestamptz decided_at
        uuid decided_by_id FK
        varchar decision_comment
        timestamptz cancelled_at
        timestamptz created_at
        timestamptz updated_at
    }
    leave_adjustments {
        uuid id PK
        uuid employee_id FK
        int year
        int minutes
        varchar reason
        uuid created_by_id FK
        timestamptz created_at
    }
    deputy_assignments {
        uuid id PK
        uuid principal_id FK
        uuid deputy_id FK
        date start_date
        date end_date
        uuid created_by_id FK
        timestamptz created_at
        uuid revoked_by_id FK
        timestamptz revoked_at
    }
    notifications {
        uuid id PK
        uuid recipient_id FK
        uuid actor_id FK
        notification_type type
        uuid timesheet_id FK
        uuid absence_request_id FK
        uuid deputy_assignment_id FK
        timestamptz created_at
        timestamptz read_at
    }
    closed_periods {
        uuid id PK
        date start_date
        date end_date
        uuid closed_by_id FK
        timestamptz closed_at
    }

    teams |o--o{ employees : "team_id"
    positions |o--o{ employees : "position_id"
    employees |o--o{ employees : "manager_id"
    employees ||--o| users : "employee_id"
    users ||--o{ user_roles : "user_id"
    roles ||--o{ user_roles : "role_id"
    clients ||--o{ projects : "client_id"
    employees ||--o{ projects : "owner_id"
    projects ||--o{ project_members : "project_id"
    employees ||--o{ project_members : "employee_id"
    employees ||--o{ time_entries : "employee_id"
    projects ||--o{ time_entries : "project_id"
    employees ||--o{ timesheets : "employee_id"
    timesheets ||--|{ timesheet_history : "timesheet_id"
    employees ||--o{ absence_requests : "employee_id"
    employees ||--o{ leave_adjustments : "employee_id"
    employees ||--o{ deputy_assignments : "principal_id, deputy_id"
    employees ||--o{ notifications : "recipient_id, actor_id"
    timesheets |o--o{ notifications : "timesheet_id"
    absence_requests |o--o{ notifications : "absence_request_id"
    deputy_assignments |o--o{ notifications : "deputy_assignment_id"
    employees ||--o{ closed_periods : "closed_by_id"
```

*Rysunek: model logiczny. Pominięto klucze obce wskazujące autora decyzji lub zmiany
(`decided_by_id`, `changed_by_id`, `created_by_id`, `revoked_by_id`); wszystkie odwołują się do
`employees`.*

### Normalizacja

**Pierwsza postać normalna (1NF).** Wszystkie atrybuty są atomowe. Nie ma list ani powtarzających
się grup: członkowie projektu i role użytkownika są w osobnych tabelach asocjacyjnych, a historia
timesheetu w osobnej tabeli. Okres (np. urlopu) to dwie kolumny dat, a nie tekst. Każda tabela ma
klucz główny.

**Druga postać normalna (2NF).** Klucze złożone mają tylko tabele asocjacyjne. W `project_members`
jedyny atrybut niekluczowy `added_at` zależy od całego klucza (kiedy *ten* pracownik dołączył do
*tego* projektu), a `user_roles` nie ma atrybutów niekluczowych. Pozostałe tabele mają klucz
jednokolumnowy, więc częściowe zależności nie występują.

**Trzecia postać normalna (3NF) i postać Boyce'a-Codda (BCNF).** W każdej tabeli atrybuty niekluczowe
zależą tylko od klucza. Informacje o innych obiektach są dostępne przez klucze obce, a nie
kopiowane: pracownik przechowuje `team_id`, a nie nazwę zespołu, a wpis czasu przechowuje
`project_id`, a nie klienta projektu (klient wynika z projektu). Determinantami zależności są tylko
klucze kandydujące, np.:

- `employees`: `id → wszystkie atrybuty`, `email → id` (e-mail jest kluczem kandydującym,
  unikalnym);
- `timesheets`: `id → wszystkie atrybuty`, `(employee_id, week_start) → id` (jeden timesheet na
  tydzień, indeks unikalny);
- `closed_periods`: `start_date → end_date`. Nie narusza to BCNF, bo `start_date` jest kluczem
  kandydującym: okresy nie mogą na siebie zachodzić (ograniczenie wykluczające), więc dwa okresy
  nie mają tej samej daty początku.

**Świadome odstępstwa (redundancja kontrolowana).** W kilku miejscach schemat przechowuje wartość,
którą da się wyprowadzić z innych danych. Za każdym razem spójność zapewnia baza danych albo
wartość jest celowo zamrożonym stanem z danej chwili:

| Dane | Zależność | Uzasadnienie i ochrona spójności |
|------|-----------|----------------------------------|
| `time_entries.work_date` | `started_at → work_date` (data w strefie Europe/Warsaw) | Kolumna generowana (`GENERATED ALWAYS … STORED`), której nie da się ustawić ręcznie. Służy do indeksowania i grupowania po dniu. |
| `absence_requests.working_days`, `working_minutes` | wynikają z okresu, kalendarza świąt i etatu pracownika | Stan z chwili złożenia wniosku: późniejsza zmiana etatu nie zmienia już rozliczonego urlopu. Wyzwalacz zabrania zmiany tych kolumn, a CHECK sprawdza ich zakres. |
| `closed_periods.end_date` | `start_date → end_date` | Umożliwia ograniczenie wykluczające na zakresie dat i zapytania „czy dzień jest zamknięty”. CHECK wymusza pełny miesiąc kalendarzowy. |
| `users.email`, `user_name` i `employees.email` | ten sam adres e-mail | `users` to tabela ASP.NET Core Identity z jej własnymi kolumnami. Aplikacja ustawia login konta na e-mail pracownika przy tworzeniu konta. |
| `timesheets.decided_*` i `timesheet_history` | ostatnia decyzja jest też ostatnim wierszem historii | Historia jest dziennikiem (dopisywanym wyłącznie przez wyzwalacz). Bieżący stan w `timesheets` pozwala na proste zapytania i ograniczenia CHECK. |

Sumy godzin tygodnia i salda urlopów nie są przechowywane (widok i obliczenia w aplikacji), żeby
uniknąć anomalii aktualizacji przy każdej zmianie wpisu.

## 3.1.3. Model fizyczny i ograniczenia integralności danych

### Konwencje i typy danych

Nazwy tabel i kolumn są pisane `snake_case` (konwencja PostgreSQL), a ograniczenia mają przedrostki
określające ich rodzaj: `pk_`, `fk_`, `ix_`, `ck_`, `ex_`. Wszystkie kolumny poza wymienionymi jako
opcjonalne mają `NOT NULL`.

| Dane | Typ PostgreSQL | Uzasadnienie |
|------|----------------|--------------|
| Identyfikatory | `uuid` w wersji 7, nadawany przez aplikację | Znany przed zapisem (powiązane obiekty zapisuje się w jednej transakcji). Wartości rosną w czasie, więc wstawianie do indeksu B-drzewa jest wydajne. Nie ujawnia liczby rekordów. |
| Historia timesheetów | `bigint GENERATED ALWAYS AS IDENTITY` | Wiersze wstawia tylko wyzwalacz; kolejność wstawienia jest naturalnym porządkiem. |
| Momenty w czasie | `timestamp with time zone` | Zapisywane w UTC, niezależnie od strefy serwera. |
| Daty kalendarzowe | `date` | Data zatrudnienia, dni urlopu, tydzień, miesiąc: nie zależą od strefy czasowej. |
| Teksty | `varchar(n)` | Limity długości: imię i nazwisko 100, nazwy zespołu i stanowiska 100, nazwy klienta i projektu 200, e-mail 256, opis wpisu 500, opis zespołu 500, opis projektu 2000, komentarze 1000, uzasadnienie korekty 500. |
| Statusy i rodzaje | typy wyliczeniowe: `project_status`, `timesheet_status`, `absence_type`, `absence_request_status`, `notification_type` | Baza odrzuca nieznaną wartość; zajmują 4 bajty. |
| Nazwy unikalne bez względu na wielkość liter | kolacja ICU `case_insensitive` (`und-u-ks-level2`, niedeterministyczna) | „Backend” i „backend” to ta sama nazwa zespołu: porównania i indeksy unikalne ignorują wielkość liter. |
| Okresy | typy zakresowe `daterange`, `tstzrange` w ograniczeniach wykluczających | Operator `&&` (nakładanie się) z indeksem GiST (rozszerzenie `btree_gist`). |

### Tabele

| Tabela | Zawartość | Szacowany przyrost (1000 pracowników) |
|--------|-----------|---------------------------------------|
| `employees`, `users`, `user_roles` | pracownicy, konta, role kont | setki rocznie |
| `teams`, `positions`, `clients`, `projects`, `project_members` | struktura organizacyjna, klienci i projekty | dziesiątki–setki rocznie |
| `time_entries` | wpisy czasu pracy | ok. 660 000 rocznie |
| `timesheets`, `timesheet_history` | tygodniowe timesheety i ich historia | ok. 52 000 i 110 000 rocznie |
| `absence_requests`, `leave_adjustments` | wnioski o nieobecność, korekty limitów | ok. 10 000 i setki rocznie |
| `deputy_assignments` | zastępstwa | setki rocznie |
| `notifications` | powiadomienia | ok. 130 000 rocznie |
| `closed_periods` | zamknięte miesiące | 12 rocznie |

Największa tabela, `time_entries`, ma wiersz o rozmiarze ok. 150 B. Daje to ok. 100 MB danych
i podobną ilość indeksów rocznie, czyli kilka GB w ciągu dekady: zgodnie z założeniem 2.3.2
wystarcza pojedyncza instancja PostgreSQL. Gdyby tabela urosła znacznie bardziej, można ją
partycjonować po `work_date` (np. rocznie) bez zmiany aplikacji.

### Ograniczenia integralności

**Klucze główne.** Każda tabela ma klucz główny (`pk_<tabela>`). Tabele asocjacyjne mają klucz
złożony: `pk_project_members (project_id, employee_id)` zapewnia, że pracownik jest członkiem
projektu co najwyżej raz.

**Klucze obce i usuwanie.** Wszystkie odwołania są kluczami obcymi. Domyślną regułą jest
`ON DELETE RESTRICT`: nie można usunąć pracownika, klienta, projektu, zespołu ani stanowiska, do
którego odwołują się inne dane. Historia czasu pracy, decyzji i nieobecności nie może więc zniknąć,
a odejście pracownika zapisuje się datą zakończenia zatrudnienia, a nie usunięciem.
`ON DELETE CASCADE` mają tylko dane, które nie mają znaczenia bez obiektu nadrzędnego: członkostwa
z projektem, historia z timesheetem, powiadomienia z obiektem, którego dotyczą, oraz tabele Identity
z kontem lub rolą.

**Unikalność.**

| Indeks unikalny | Reguła |
|-----------------|--------|
| `ix_employees_email`, `UserNameIndex`, `RoleNameIndex` | unikalny e-mail pracownika, login konta, nazwa roli |
| `ix_users_employee_id` | pracownik ma co najwyżej jedno konto |
| `ix_teams_name`, `ix_positions_name`, `ix_clients_name` | unikalne nazwy (bez względu na wielkość liter, dzięki kolacji) |
| `ix_projects_client_id_name` (częściowy, `WHERE status <> 'archived'`) | nazwy projektów klienta są unikalne; projekt zarchiwizowany zwalnia nazwę |
| `ix_timesheets_employee_id_week_start` | jeden timesheet pracownika na tydzień |

**Ograniczenia CHECK.**

| Tabela | Ograniczenie | Reguła |
|--------|--------------|--------|
| `teams`, `positions`, `clients`, `projects`, `time_entries` | `ck_*_name_not_blank`, `ck_time_entries_description_not_blank` | nazwa (opis) nie jest pusta ani nie składa się z samych spacji |
| `employees` | `ck_employees_manager_not_self` | pracownik nie jest swoim przełożonym |
| | `ck_employees_employment_period` | zatrudnienie nie kończy się przed rozpoczęciem |
| | `ck_employees_prior_seniority` | wcześniejszy staż 0–600 miesięcy |
| | `ck_employees_working_time` | etat to ułamek od 1/16 do 1/1, a dzień pracy ma całkowitą liczbę minut (`480 · licznik` dzieli się przez mianownik) |
| `projects` | `ck_projects_status_dates` | daty pasują do statusu: aktywny – bez dat; zamknięty – `closed_at`; zarchiwizowany – obie daty, archiwizacja nie wcześniej niż zamknięcie |
| `time_entries` | `ck_time_entries_period` | koniec po początku |
| | `ck_time_entries_single_day` | wpis mieści się w jednym dniu (czasu polskiego) |
| `timesheets` | `ck_timesheets_week_start_monday` | tydzień zaczyna się w poniedziałek |
| | `ck_timesheets_decision` | dane decyzji pasują do statusu; odrzucenie ma niepusty komentarz |
| | `ck_timesheets_not_own_decision` | nikt nie decyduje o własnym timesheecie |
| `absence_requests` | `ck_absence_requests_period` | okres w obrębie jednego roku kalendarzowego |
| | `ck_absence_requests_working_days` | od 1 dnia roboczego do długości okresu |
| | `ck_absence_requests_working_minutes` | każdy dzień ma tyle samo minut, najwyżej 8 godzin |
| | `ck_absence_requests_decision` | dane decyzji i wycofania pasują do statusu; odrzucenie ma uzasadnienie |
| | `ck_absence_requests_not_own_decision` | nikt nie decyduje o własnym wniosku |
| `leave_adjustments` | `ck_leave_adjustments_minutes`, `ck_leave_adjustments_reason` | korekta niezerowa, najwyżej ±48 000 minut (100 dni po 8 h), z uzasadnieniem |
| `deputy_assignments` | `ck_deputy_assignments_not_self`, `_period`, `_revocation` | nikt nie zastępuje sam siebie; okres poprawny; odwołanie ma autora i datę |
| `notifications` | `ck_notifications_subject` | wypełniony jest dokładnie ten klucz obcy, którego wymaga rodzaj powiadomienia |
| `closed_periods` | `ck_closed_periods_calendar_month` | okres to pełny miesiąc kalendarzowy |

**Ograniczenia wykluczające (EXCLUDE).** Wyrażają reguły „okresy nie mogą się nakładać”, których
nie da się zapisać jako UNIQUE ani CHECK. Podobna kontrola w aplikacji (odczyt, a potem zapis)
przepuściłaby dwie równoległe transakcje; ograniczenie w bazie jest odporne na współbieżność.

| Ograniczenie | Reguła |
|--------------|--------|
| `ex_time_entries_no_overlap` `(employee_id WITH =, tstzrange(started_at, ended_at) WITH &&)` | wpisy pracownika nie nakładają się. Działający stoper ma zakres nieograniczony z prawej strony, więc pracownik ma najwyżej jeden stoper. |
| `ex_absence_requests_no_overlap` `(employee_id WITH =, daterange(start_date, end_date, '[]') WITH &&) WHERE status IN ('pending', 'approved')` | oczekujące i zaakceptowane nieobecności pracownika nie nakładają się; odrzucone i wycofane nie blokują terminu |
| `ex_deputy_assignments_no_overlap` `(principal_id WITH =, daterange(…) WITH &&) WHERE revoked_at IS NULL` | przełożony ma w danym dniu najwyżej jednego zastępcę |
| `ex_closed_periods_no_overlap` `(daterange(start_date, end_date, '[]') WITH &&)` | żaden miesiąc nie jest zamknięty dwa razy |

Reguły obejmujące wiele wierszy lub tabel albo zależne od poprzedniego stanu wiersza (przejścia
statusów, blokady po wysłaniu timesheetu i zamknięciu okresu, hierarchia bez cykli) realizują
wyzwalacze opisane w 3.1.4.

### Indeksy

Poza indeksami kluczy głównych i unikalnych każdy klucz obcy ma indeks. PostgreSQL nie tworzy ich
sam, a są potrzebne do złączeń i do sprawdzania `RESTRICT` przy usuwaniu. Pozostałe indeksy
odpowiadają najczęstszym zapytaniom:

| Indeks | Zastosowanie |
|--------|--------------|
| `ix_time_entries_employee_id_work_date` | tydzień pracownika (timesheet), widok `weekly_work_time`, raporty |
| `ix_time_entries_running` (częściowy, `WHERE ended_at IS NULL`) | działający stoper pracownika |
| `ix_timesheets_submitted` (częściowy, `WHERE status = 'submitted'`) | lista timesheetów do zatwierdzenia |
| `ix_absence_requests_employee_id_start_date` | wnioski pracownika, saldo urlopu w roku |
| `ix_absence_requests_pending` (częściowy, `WHERE status = 'pending'`) | lista wniosków do rozpatrzenia |
| `ix_notifications_recipient_id_created_at` (malejąco po dacie) | lista powiadomień od najnowszych |
| `ix_notifications_unread` (częściowy, `WHERE read_at IS NULL`) | licznik nieprzeczytanych |
| `ix_employees_last_name_first_name` | listy i wyszukiwanie pracowników |
| `ix_projects_status` | listy projektów aktywnych i zakończonych |
| indeksy GiST ograniczeń wykluczających | wyszukiwanie nakładających się okresów (kalendarz nieobecności, „czy dzień jest zamknięty”) |

Indeksy częściowe obejmują tylko niewielką część wierszy (np. oczekujące wnioski), więc są małe
i nie rosną razem z historią.

## 3.1.4. Inne elementy schematu – mechanizmy przetwarzania danych

### Kolumna generowana

`time_entries.work_date` jest kolumną generowaną i przechowywaną:

```sql
work_date date GENERATED ALWAYS AS ((started_at AT TIME ZONE 'Europe/Warsaw')::date) STORED
```

Dzień pracy zależy od strefy czasowej firmy, a nie serwera. Liczy go baza, więc wszystkie zapytania
(tydzień, miesiąc, raport) grupują wpisy tak samo, a indeks `(employee_id, work_date)` może z tej
kolumny korzystać.

### Widok

`weekly_work_time` sumuje zakończone wpisy pracownika w tygodniu. Korzystają z niego lista
timesheetów do zatwierdzenia i zestawienia czasu pracy; aplikacja odczytuje go jak tabelę (encja
bez klucza w EF Core).

```sql
CREATE VIEW weekly_work_time AS
SELECT employee_id,
       iso_week_start(work_date) AS week_start,
       count(*)::int AS entry_count,
       sum(extract(epoch FROM ended_at - started_at))::bigint AS total_seconds
FROM time_entries
WHERE ended_at IS NOT NULL
GROUP BY employee_id, iso_week_start(work_date);
```

### Funkcje

| Funkcja | Działanie |
|---------|-----------|
| `iso_week_start(date)`, `month_start(date)` | poniedziałek tygodnia i pierwszy dzień miesiąca, w którym leży data (`IMMUTABLE`, używane w widoku i wyzwalaczach) |
| `timesheet_lock_key(employee_id, week_start)`, `settlement_period_lock_key(first_day)`, `leave_balance_lock_key(employee_id, year)` | klucze blokad doradczych (*advisory locks*) dla tygodnia pracownika, miesiąca i salda urlopu w roku |
| `settlement_period_closed(date)` | czy dzień leży w zamkniętym okresie; najpierw zakłada współdzieloną blokadę miesiąca |
| funkcje wyzwalaczy (poniżej) | sprawdzanie reguł biznesowych i zapis historii |

### Wyzwalacze

| Wyzwalacz | Tabela i zdarzenie | Działanie |
|-----------|--------------------|-----------|
| `trg_employees_manager_hierarchy` | `employees`, przed INSERT i UPDATE `manager_id` | odrzuca zmianę, która utworzyłaby cykl w hierarchii (rekurencyjne CTE od nowego przełożonego w górę) |
| `trg_time_entries_closed_period` | `time_entries`, przed INSERT, UPDATE, DELETE | wpisów zamkniętego okresu nie można dodać, zmienić, usunąć ani przenieść do lub z niego |
| `trg_time_entries_project_rules` | `time_entries`, przed INSERT, UPDATE, DELETE | czas można rejestrować tylko w aktywnym projekcie, którego pracownik jest członkiem; wpisy projektu zarchiwizowanego są tylko do odczytu |
| `trg_time_entries_timesheet_lock` | `time_entries`, przed INSERT, UPDATE, DELETE | wpisów tygodnia wysłanego lub zatwierdzonego nie można zmieniać (odrzucenie je odblokowuje) |
| `trg_timesheets_workflow` | `timesheets`, przed INSERT i UPDATE | dozwolone przejścia statusów: nowy → wysłany, wysłany → zatwierdzony / odrzucony, odrzucony → wysłany. Nie można wysłać tygodnia z działającym stoperem ani zmienić timesheetu tygodnia leżącego w całości w zamkniętych okresach |
| `trg_timesheets_history` | `timesheets`, po INSERT i UPDATE `status` | dopisuje wiersz do `timesheet_history` (kto, kiedy, komentarz). Aplikacja nie ma prawa zapisu do tej tabeli; funkcja wyzwalacza działa z uprawnieniami właściciela (`SECURITY DEFINER`, 3.1.5) |
| `trg_absence_requests_check` | `absence_requests`, przed INSERT, UPDATE, DELETE | nowe wnioski są oczekujące; dozwolone przejścia: oczekujący → zaakceptowany / odrzucony / wycofany, zaakceptowany → wycofany. Pracownik, rodzaj, okres i czas pracy wniosku są niezmienne; nieobecności z dniem w zamkniętym okresie nie można zmienić |
| `trg_leave_adjustments_append_only`, `trg_leave_adjustments_no_truncate` | `leave_adjustments`, przed UPDATE, DELETE, TRUNCATE | korekty limitów można tylko dopisywać; błąd koryguje się korektą odwrotną |
| `trg_deputy_assignments_check`, `trg_deputy_assignments_no_truncate` | `deputy_assignments`, przed UPDATE, DELETE, TRUNCATE | zastępstwa są niezmienne; jedyną zmianą jest jednokrotne odwołanie |
| `trg_closed_periods_check`, `trg_closed_periods_no_truncate` | `closed_periods`, przed INSERT, UPDATE, DELETE, TRUNCATE | zamknięcia nie można cofnąć. Zamknąć można tylko okres bez działającego stopera, timesheetu oczekującego na decyzję i oczekującego wniosku o nieobecność |

Wyzwalacze zgłaszają błąd `check_violation` (SQLSTATE 23514) z nazwą reguły, np.
`ck_timesheets_status_transition`, tak jak zwykłe ograniczenie CHECK. Aplikacja sprawdza te reguły
wcześniej i podaje użytkownikowi szczegółowy komunikat. Jeśli baza mimo to odrzuci zmianę (np. przy
równoległej zmianie tych samych danych), API zwraca błąd 422 (CHECK, wyzwalacz) albo 409
(unikalność, klucz obcy, wykluczenie) bez ujawniania szczegółów SQL. Przykładowy wyzwalacz, który
pilnuje, by hierarchia przełożonych nie miała cykli:

```sql
CREATE FUNCTION employees_check_manager_hierarchy() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    -- Szereguje zmiany hierarchii: dwie równoległe transakcje (A -> B i B -> A)
    -- nie mogą razem utworzyć cyklu.
    PERFORM pg_advisory_xact_lock(hashtext('employees.manager_id'));

    IF EXISTS (
        WITH RECURSIVE chain AS (
            SELECT NEW.manager_id AS id
            UNION
            SELECT e.manager_id
            FROM employees e
            JOIN chain c ON e.id = c.id
            WHERE e.manager_id IS NOT NULL
        )
        SELECT 1 FROM chain WHERE id = NEW.id
    ) THEN
        RAISE EXCEPTION 'Employee % cannot report to %: the reporting chain would contain a cycle.',
            NEW.id, NEW.manager_id
            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_employees_manager_hierarchy';
    END IF;

    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_employees_manager_hierarchy
    BEFORE INSERT OR UPDATE OF manager_id ON employees
    FOR EACH ROW
    WHEN (NEW.manager_id IS NOT NULL AND NEW.manager_id <> NEW.id)
    EXECUTE FUNCTION employees_check_manager_hierarchy();
```

### Współbieżność

Transakcje działają na domyślnym poziomie izolacji READ COMMITTED. Reguły, których sprawdzenie
wymaga odczytu innych wierszy, chronią się przed równoległymi zmianami blokadami:

- **Blokady doradcze na czas transakcji** (`pg_advisory_xact_lock`) mają klucz wyliczany z danych.
  Zmiana wpisów tygodnia zakłada blokadę tygodnia współdzieloną, a wysłanie timesheetu wyłączną.
  Tak samo zmiana danych miesiąca i jego zamknięcie (blokada miesiąca). Aplikacja przed sprawdzeniem
  salda urlopu blokuje saldo pracownika w roku. Wysłanie timesheetu czeka więc na trwające zmiany
  wpisów, a zmiany wpisów czekają na zakończenie wysyłania.
- **`SELECT … FOR SHARE`** w wyzwalaczu wpisów czasu blokuje wiersz projektu i członkostwa:
  równoległe zamknięcie projektu lub usunięcie członka czeka na koniec transakcji dodającej wpis.
- **Stała kolejność blokad** wyklucza zakleszczenia: najpierw saldo urlopu, potem miesiące
  (rosnąco), na końcu tygodnie. Wyzwalacze w PostgreSQL uruchamiają się w kolejności alfabetycznej
  nazw, dlatego wyzwalacz okresów (`trg_time_entries_closed_period`) działa przed wyzwalaczem
  tygodni (`trg_time_entries_timesheet_lock`).

### Mechanizmy po stronie aplikacji

- Kolumny `created_at` i `updated_at` ustawia aplikacja przy zapisie (`AppDbContext.SaveChanges`)
  z jednego, podmienialnego w testach zegara.
- Obliczenia prawa pracy (święta, normy czasu pracy, wymiar urlopu, dni i godziny robocze wniosku)
  wykonuje biblioteka F# `HrSystem.LaborLaw`. Ich wyniki baza tylko przechowuje (wnioski)
  i sprawdza ich zakres.
- Dane przykładowe (`Seed:DemoData`) aplikacja zapisuje przez ten sam model domenowy i w tej samej
  kolejności co użytkownicy, więc przechodzą przez wszystkie ograniczenia i wyzwalacze.

Każda reguła bazy danych ma test integracyjny na prawdziwym PostgreSQL (`HrSystem.Api.Tests/Persistence`).
Testy wprowadzają niedozwolone zmiany bezpośrednio do bazy, z pominięciem logiki aplikacji,
i sprawdzają, że baza je odrzuca z oczekiwanym kodem błędu i nazwą ograniczenia. Zmiany, do których
rola aplikacji nie ma uprawnień (3.1.5), testy wykonują jako właściciel schematu: wyzwalacze
zatrzymują także jego.

## 3.1.5. Projekt mechanizmów bezpieczeństwa na poziomie bazy danych

### Mechanizmy zrealizowane

- **Hasła** są przechowywane wyłącznie jako skróty (`users.password_hash`, PBKDF2 z HMAC-SHA512
  i losową solą, ASP.NET Core Identity). Kolumna `security_stamp` unieważnia sesje po zmianie hasła,
  a `access_failed_count` i `lockout_end` blokują konto po pięciu nieudanych logowaniach.
- **Integralność niezależna od aplikacji.** Reguły z 3.1.3 i 3.1.4 obowiązują także przy dostępie do
  bazy z pominięciem aplikacji (konsola SQL, błąd w kodzie). Nie można np. zmienić zatwierdzonego
  tygodnia, cofnąć zamknięcia miesiąca, zmienić korekty urlopu ani zastępstwa, ani zatwierdzić
  własnego wniosku.
- **Ślad zmian.** Decyzje zapisują kto i kiedy (`decided_by_id`, `decided_at`, `created_by_id`,
  `revoked_by_id`, `closed_by_id`). Historia timesheetów jest dopisywana wyłącznie przez wyzwalacz.
  Korekty urlopów i zastępstwa są niezmienne, więc same są dziennikiem.
- **Brak usuwania danych historycznych:** klucze obce `RESTRICT` (3.1.3).
- **Role bazy danych z minimalnymi uprawnieniami.** Aplikacja nie może zmienić schematu ani
  historii (opis niżej).
- **Dane uwierzytelniające poza repozytorium.** W środowisku Docker hasła ról logowania
  (`POSTGRES_PASSWORD`, `DB_MIGRATOR_PASSWORD`, `DB_API_PASSWORD`) pochodzą ze zmiennych
  środowiskowych (plik `.env`).
- **Kopie zapasowe** robi się narzędziami `pg_dump` / `pg_restore` (README), a dane są w osobnym
  wolumenie Dockera.

### Role bazy danych

Aplikacja łączy się z bazą zgodnie z zasadą minimalnych uprawnień. Role tworzy skrypt
`db/init/01-roles.sh`, który obraz PostgreSQL uruchamia przy tworzeniu wolumenu danych, a
uprawnienia nadaje migracja `AddDatabaseRoles`. Uprawnienia mają role grupowe (bez logowania), a
role logowania tylko do nich należą.

| Rola | Logowanie | Uprawnienia | Kto używa |
|------|-----------|-------------|-----------|
| `hr_owner` | nie | właściciel bazy, schematu `public` i wszystkich obiektów utworzonych przez migracje | nikt bezpośrednio |
| `hr_migrator` | tak | członek `hr_owner`; jego sesje działają jako `hr_owner` (`ALTER ROLE … SET role`), więc nowe obiekty należą do `hr_owner` | krok migracji przy starcie API (parametr połączenia `ConnectionStrings:Migrations`) |
| `hr_app` | nie | `SELECT, INSERT, UPDATE, DELETE` na tabelach i użycie sekwencji, bez DDL i `TRUNCATE`. Na tabelach dopisywanych (`leave_adjustments`, `closed_periods`) tylko `SELECT, INSERT`; na `timesheet_history` i `__EFMigrationsHistory` tylko `SELECT`; bez `DELETE` na `absence_requests`, `timesheets` i `deputy_assignments` | – |
| `hr_api` | tak | członek `hr_app` | aplikacja (API, `ConnectionStrings:Database`) |
| `hr_readonly` | nie | `SELECT` na tabelach, widoku i sekwencjach | raporty i analiza: administrator nadaje ją kontu logowania |
| `hr` | tak | superużytkownik (`POSTGRES_USER`) | administracja, kopie zapasowe |

Skrypt tworzący role (psql podstawia hasła ze zmiennych środowiskowych):

```sql
CREATE ROLE hr_owner NOLOGIN;
CREATE ROLE hr_app NOLOGIN;
CREATE ROLE hr_readonly NOLOGIN;

CREATE ROLE hr_migrator LOGIN PASSWORD :'migrator_password' IN ROLE hr_owner;
-- Obiekty tworzone przez migracje należą do hr_owner, nie do roli logowania.
ALTER ROLE hr_migrator SET role = 'hr_owner';

CREATE ROLE hr_api LOGIN PASSWORD :'api_password' IN ROLE hr_app;

-- Właściciel bazy jest też właścicielem jej schematu public (pg_database_owner).
ALTER DATABASE hr_system OWNER TO hr_owner;
```

Migracja `AddDatabaseRoles` (nazwę bazy wstawia `format(…, current_database())`):

```sql
REVOKE ALL ON DATABASE hr_system FROM PUBLIC;
GRANT CONNECT ON DATABASE hr_system TO hr_app, hr_readonly;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO hr_app, hr_readonly;

GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO hr_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO hr_app;  -- kolumny IDENTITY tabel Identity
REVOKE INSERT, UPDATE, DELETE ON "__EFMigrationsHistory", weekly_work_time, timesheet_history FROM hr_app;
REVOKE UPDATE, DELETE ON leave_adjustments, closed_periods FROM hr_app;
REVOKE DELETE ON absence_requests, timesheets, deputy_assignments FROM hr_app;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO hr_readonly;
GRANT SELECT ON ALL SEQUENCES IN SCHEMA public TO hr_readonly;

-- Historię dopisuje wyzwalacz z uprawnieniami właściciela funkcji, nie aplikacji.
-- Stała search_path nie pozwala podsunąć funkcji obiektów z innego schematu.
ALTER FUNCTION timesheets_record_history() SECURITY DEFINER SET search_path = public, pg_temp;

-- Te same uprawnienia dla tabel tworzonych przez kolejne migracje (tworzy je hr_owner).
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO hr_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO hr_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO hr_readonly;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON SEQUENCES TO hr_readonly;
```

Odebranie uprawnień uzupełnia wyzwalacze (obrona w głąb). Przejęte konto aplikacji nie zmieni
schematu, nie wyłączy wyzwalaczy (wymaga to bycia właścicielem tabeli), nie wyczyści tabel
poleceniem `TRUNCATE` i nie zmieni historii. Baza odrzuca takie polecenia błędem
`insufficient_privilege` (SQLSTATE 42501), zanim zadziałają wyzwalacze.

Aplikacja ma dwa parametry połączenia: `ConnectionStrings:Database` (`hr_api`) do pracy i
`ConnectionStrings:Migrations` (`hr_migrator`) wyłącznie do zastosowania migracji przy starcie.
Dane startowe (konta, dane przykładowe) aplikacja zapisuje już jako `hr_api`. Testy integracyjne
uruchamiają ten sam skrypt w kontenerze testowym, a API łączy się w nich jako `hr_api`. Każdy test
sprawdza więc także, że uprawnienia aplikacji wystarczają. Osobne testy (`DatabaseRolesTests`)
sprawdzają, że `hr_api` nie może zmienić schematu ani historii, że tylko role aplikacji mogą
połączyć się z bazą i że właścicielem wszystkich obiektów jest `hr_owner`.

### Bezpieczeństwo na poziomie wierszy

Rozważono zabezpieczenie na poziomie wierszy (*Row-Level Security*), np. tak, by przełożony widział
w bazie tylko wnioski podwładnych. Na tym etapie go nie zastosowano. Wszyscy użytkownicy łączą się
przez jedną rolę aplikacji i pulę połączeń, więc tożsamość użytkownika trzeba by przekazywać w
każdej transakcji (`SET LOCAL app.employee_id = …`). Ponadto reguły dostępu (bezpośredni
przełożony, zastępca w danym okresie, HR dla osób bez przełożonego, koniec zatrudnienia) musiałyby
istnieć w dwóch miejscach: w politykach SQL i w aplikacji. Dostęp do wierszy sprawdza więc warstwa
aplikacji w jednym miejscu (`Approvers`), a baza pilnuje integralności. RLS jest przewidziane
w trzecim etapie dla danych najbardziej poufnych (wynagrodzenia, oceny), dostępnych tylko dla HR
i uprawnionych przełożonych: tam reguła jest prosta, a skutek jej obejścia najpoważniejszy.

### Pozostałe zalecenia dla wdrożenia produkcyjnego

- Port bazy nie powinien być wystawiony poza sieć aplikacji. W `docker-compose.yml` jest wystawiony
  tylko na potrzeby programowania.
- Migracje powinien wykonywać osobny krok wdrożenia (np. pakiet migracji EF Core), tak by API znało
  tylko hasło `hr_api`. W `docker-compose.yml` API wykonuje je samo przy starcie, więc zna też hasło
  `hr_migrator`.
- Połączenie aplikacji z bazą na osobnym serwerze powinno być szyfrowane (`sslmode=verify-full`).
- Kopie zapasowe powinny być wykonywane automatycznie (np. codzienny `pg_dump` lub archiwizacja WAL
  z odtwarzaniem do punktu w czasie), szyfrowane i okresowo odtwarzane na próbę.
- Dziennik audytu z wymagania 2.3.3 (trzeci etap): tabela dopisywana przez wyzwalacze `AFTER INSERT
  OR UPDATE OR DELETE` na danych kadrowych i rolach. Identyfikator użytkownika aplikacji przekazywany
  przez `SET LOCAL` w transakcji; tabela tylko z prawem `INSERT` dla `hr_app`.
