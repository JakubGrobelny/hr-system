# HR System

A web application for time tracking, absence management and selected HR processes in small and
medium-sized service companies and software houses. It was built as a university project
(_Projektowanie i programowanie aplikacji i systemów biznesowych_, Uniwersytet Dolnośląski DSW).

| Area     | Technology                                                       |
|----------|------------------------------------------------------------------|
| Backend  | C# / ASP.NET Core 10 (REST API), ASP.NET Core Identity           |
| Data     | PostgreSQL 17, Entity Framework Core 10 (code-first migrations)  |
| Frontend | TypeScript, React 19, Vite, React Router, TanStack Query, Mantine |
| Runtime  | Docker / Docker Compose (PostgreSQL + API + nginx serving the SPA) |

See [docs/architecture.md](docs/architecture.md) for a description of the architecture.

## Repository layout

```
backend/                     ASP.NET Core solution (HrSystem.slnx)
  src/HrSystem.Domain/         entities and business rules (no dependencies)
  src/HrSystem.LaborLaw/       F# library: Polish public holidays, working time norms, annual leave (also part-time)
  src/HrSystem.Application/    use cases (application services), DTOs, abstractions
  src/HrSystem.Infrastructure/ EF Core + PostgreSQL, ASP.NET Core Identity, migrations, seeding
  src/HrSystem.Api/            REST controllers, authentication/authorization, error handling
  tests/HrSystem.Api.Tests/    integration tests of the HTTP API and the database (PostgreSQL)
  tests/HrSystem.LaborLaw.Tests/ F# unit and property-based tests (FsCheck) of the labour law library
frontend/                    React single-page application
db/init/                     PostgreSQL init script: database roles (run when the Docker volume is created)
docs/                        technical documentation
docker-compose.yml           full local environment
```

## Running the application

### Option A – everything in Docker

```bash
cp .env.example .env        # optional: change passwords, disable demo accounts
docker compose up --build
```

The application is then available at <http://localhost:8080>. PostgreSQL is also exposed on
`localhost:5432`, so it can be inspected with any database client.

The API connects to the database with least privilege, as `hr_api`, and applies migrations as
`hr_migrator`. `db/init/01-roles.sh` creates both, and the other database roles, when the
database volume is created ([Database roles](docs/architecture.md#database-roles)). A volume
created before these roles existed lacks them, and the API then cannot sign in to the database:
remove the volume with `docker compose down -v` (this deletes its data).

### Option B – local development

Requirements: [.NET SDK 10](https://dotnet.microsoft.com/download), Node.js 24 (≥ 22.22) and Docker
(for PostgreSQL and the backend tests).

```bash
# 1. Database
docker compose up -d db

# 2. Backend – http://localhost:5000, API reference: http://localhost:5000/scalar
cd backend
dotnet run --project src/HrSystem.Api

# 3. Frontend – http://localhost:5173 (proxies /api to the backend)
cd frontend
npm install
npm run dev
```

On startup the backend applies pending migrations (as `hr_migrator`) and seeds roles and user
accounts (as `hr_api`). The development connection strings use the default passwords from
`docker-compose.yml`.

### Demo accounts

Created when `Seed:DemoUsers` is enabled (Development and the default Docker setup):

| E-mail              | Password    | Roles                   |
|---------------------|-------------|-------------------------|
| `admin@hr.local`    | `Admin123!` | Administrator, Employee |
| `hr@hr.local`       | `Demo123!`  | HR, Employee            |
| `manager@hr.local`  | `Demo123!`  | Manager, Employee       |
| `employee@hr.local` | `Demo123!`  | Employee                |

Jan Wiśniewski (`employee@hr.local`) reports to Piotr Nowak (`manager@hr.local`). Approving
timesheets and absence requests follows this reporting line, set by HR, not the Manager role. A
manager can name a deputy who approves for them during a set period (Do zatwierdzenia → Wyznacz
zastępcę); HR can do it for any manager (Dane kadrowe → Zastępstwa). The Manager role only allows
creating projects.

HR sets each employee's working time (Dane kadrowe → Pracownicy → Wymiar czasu pracy). Part-time
employees get proportional annual leave and working time norms; leave is counted in hours.

Change these passwords (`.env`) and set `SEED_DEMO_USERS=false` for any non-local deployment.

### Demo data

With `Seed:DemoData` (Development and the default Docker setup; `SEED_DEMO_DATA` in `.env`), the
backend fills a database that has no teams, clients or projects yet with a sample company. It does
this once, on startup. An existing Docker database keeps its data: to start over, remove it with
`docker compose down -v`. All dates are relative to the day the data is added, so it always shows
the last ten weeks of work, absences around today, and requests waiting for a decision.

The company has ten people: the three demo accounts above and seven more, all with the password
`Demo123!`.

| Person              | E-mail                         | Team           | Reports to | Notes                                                      |
|---------------------|--------------------------------|----------------|------------|------------------------------------------------------------|
| Katarzyna Zielińska | `katarzyna.zielinska@hr.local` | Zarząd         | –          | director, Manager role; HR decides on her requests         |
| Anna Kowalska       | `hr@hr.local`                  | Kadry          | Katarzyna  | HR                                                         |
| Piotr Nowak         | `manager@hr.local`             | Zespół Backend | Katarzyna  | team lead; Ewa's deputy during her leave                   |
| Ewa Lewandowska     | `ewa.lewandowska@hr.local`     | Zespół Mobile  | Katarzyna  | team lead, Manager role; on leave now                      |
| Jan Wiśniewski      | `employee@hr.local`            | Zespół Backend | Piotr      | leave request waiting                                      |
| Magdalena Wójcik    | `magdalena.wojcik@hr.local`    | Zespół Backend | Piotr      | 3/4 time; on leave this week                               |
| Tomasz Kamiński     | `tomasz.kaminski@hr.local`     | Zespół Backend | Piotr      | Piotr's deputy during his leave                            |
| Krzysztof Woźniak   | `krzysztof.wozniak@hr.local`   | Zespół Backend | Piotr      | first job, hired 4 months ago; last week's timesheet rejected; on-demand leave today, waiting |
| Michał Dąbrowski    | `michal.dabrowski@hr.local`    | Zespół Mobile  | Ewa        | child care request waiting                                 |
| Agnieszka Szymańska | `agnieszka.szymanska@hr.local` | Zespół Mobile  | Ewa        | 1/2 time; unpaid leave request rejected                    |

Everyone has time entries for each working day of the last ten weeks, in three active projects. A
fourth project was closed after five weeks and a fifth is archived. The timesheets of those weeks
are approved, except last week's of Jan, Magdalena, Michał and Agnieszka, which wait for a
decision. The administrator has closed the months before the previous one.

## Development

### Database migrations

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <MigrationName> -p src/HrSystem.Infrastructure -s src/HrSystem.Api -o Persistence/Migrations
```

Migrations are applied automatically when the API starts, through `ConnectionStrings:Migrations`
(the `hr_migrator` role, whose objects belong to `hr_owner`). To get the SQL script instead:
`dotnet ef migrations script -p src/HrSystem.Infrastructure -s src/HrSystem.Api`. Apply it as
`hr_migrator` too, not as the superuser, so the new objects get the application's privileges.

### Database backup and restore

```bash
docker compose exec -T db pg_dump -U hr -Fc hr_system > backup.dump
docker compose exec -T db pg_restore -U hr -d hr_system --clean --if-exists < backup.dump
```

### Tests and checks

```bash
cd backend && dotnet test                         # API and database integration tests, F# library tests
cd frontend && npm test && npm run lint && npm run typecheck
```

The backend tests run against a real PostgreSQL 17 database, which
[Testcontainers](https://dotnet.testcontainers.org/) starts in Docker, so Docker has to be running.
The container is created and removed automatically.

## Schedule

- [x] **21.11.2026** – application skeleton, architecture
- [ ] **19.12.2026** – projects, time tracking / timesheets, absences, organizational structure
- [ ] **16.01.2027** – remaining features: employment history, performance reviews, reports
