# Architecture

This document describes the architecture set up in the first milestone (application skeleton).
It is the technical basis for section 3.2 of the project documentation.

## 1. Overview

The system is a **modular monolith**: a single ASP.NET Core application exposing a REST API,
used by a React single-page application and backed by one PostgreSQL database. For the expected
scale (up to a few thousand employees, ~660k time entries per year for 1000 employees) a single
deployable unit and a single relational database are sufficient, and they are much simpler to
develop, test and deploy than distributed services. Modules are kept separate inside the code base
so that the system can grow without restructuring.

```mermaid
flowchart TB
    user([User: employee / manager / HR / administrator])
    subgraph browser[Web browser]
        spa[React SPA]
    end
    subgraph server[Server – Docker Compose]
        nginx[nginx<br/>static files + reverse proxy]
        subgraph api[ASP.NET Core REST API]
            direction LR
            tt[Time tracking<br/>entries, timesheets, reports]
            abs[Absences<br/>requests, limits, deputies]
            hr[Employees / HR<br/>employment, salaries]
            prj[Projects<br/>projects, assignments]
            rev[Performance reviews<br/>self-review, manager review]
            org[Organization<br/>teams, managers]
        end
        db[(PostgreSQL)]
    end
    user --> spa
    spa -- "HTTPS, JSON (REST)" --> nginx
    nginx -- "/api/*" --> api
    api -- "EF Core / Npgsql" --> db
```

The browser talks to a **single origin**: nginx (in Docker) or the Vite dev server (in development)
serves the SPA and forwards `/api/*` to the backend. This lets the API use a strict
`SameSite=Strict` session cookie and avoids CORS configuration entirely.

## 2. Backend

### 2.1 Layers

The backend follows the Clean Architecture dependency rule: dependencies point inwards, and the
business logic does not depend on frameworks, the database or HTTP.

```mermaid
flowchart LR
    Api[HrSystem.Api] --> Application[HrSystem.Application]
    Api --> Infrastructure[HrSystem.Infrastructure]
    Infrastructure --> Application
    Application --> Domain[HrSystem.Domain]
    Application --> LaborLaw[HrSystem.LaborLaw<br/>F#]
```

| Project            | Responsibility | Key elements |
|--------------------|----------------|--------------|
| **Domain**         | Business entities and rules that must always hold. No external dependencies. | `Entity` (GUID v7 ids), `IAuditableEntity`, `DomainException`, `Employee` |
| **LaborLaw** (F#)  | Polish labour law as pure functions of dates: no state, database or clock. Its public API is designed for C# callers (static members on classes, records with `IReadOnlyList`). | `PolishCalendar` (public holidays incl. Easter-based ones, working days), `WorkingTimeFraction` (part-time work), `WorkingTime` (working time norm of a period, art. 130 KP, also part-time), `Leave` (annual leave entitlement: 20/26 days, proration, first-job accrual, part-time, in days and minutes; working days and minutes of an absence) |
| **Application**    | Use cases of the system, expressed as application services per module. Defines the abstractions it needs from the outside world. | `IAppDbContext`, `ICurrentUser`, `EmployeeService`, DTOs, `Roles`, `NotFoundException`, `ForbiddenAccessException` |
| **Infrastructure** | Implementation of the abstractions: persistence, identity, seeding. | `AppDbContext` (EF Core + Npgsql), entity configurations, migrations, `ApplicationUser`, `UserAdministrationService`, `DatabaseInitializer` |
| **Api**            | HTTP entry point: routing, (de)serialization, authentication, authorization, mapping exceptions to HTTP responses. | Controllers, `CurrentUser`, `Policies`, `GlobalExceptionHandler`, `Program.cs` |

Application services use EF Core through `IAppDbContext` (which exposes `DbSet`s) instead of a
separate repository layer. `DbSet` already implements the repository/unit-of-work patterns, and this
keeps LINQ projections to DTOs (executed as SQL) available in the use cases.

### 2.2 Functional modules

Each module from the logical diagram maps to a namespace/folder with the same name in every layer
(e.g. `HrSystem.Domain.TimeTracking`, `HrSystem.Application.TimeTracking`) and to a route in the
frontend.

| Module (documentation)  | Backend namespace | Frontend route(s)              | Milestone  |
|-------------------------|-------------------|--------------------------------|------------|
| Czas pracy              | `TimeTracking`    | `/time-tracking`, `/approvals` | 19.12.2026 |
| Nieobecności            | `Absences`        | `/absences`, `/absence-calendar`, `/approvals` | 19.12.2026 |
| Projekty                | `Projects`        | `/projects`                    | 19.12.2026 |
| Organizacja             | `Organization`    | `/organization`                | 19.12.2026 |
| Kadry (pracownicy, zatrudnienie, wynagrodzenia) | `Employees` | `/hr`             | 19.12.2026 / 16.01.2027 |
| Oceny pracownicze       | `Reviews`         | `/reviews`                     | 16.01.2027 |
| Raporty                 | `Reports`         | `/reports`                     | 16.01.2027 |
| Uwierzytelnianie i uprawnienia | `Users`, Identity | `/login`, `/admin/users`  | 21.11.2026 |

The `Employee` entity is shared by all modules: every user account is linked to exactly one employee
profile, and time entries, absence requests, reviews etc. reference the employee.

Roles decide who may *start* an action. Rights over a particular record come from the data, and
the application services check them:

| Record | Who may change it |
|--------|-------------------|
| Team, position, employee record | HR (role) |
| Client | managers (role) |
| Project: create | managers (role); the creator becomes the **owner** |
| Project: edit, change status, hand over, assign members | the project's owner, or an administrator (e.g. when the owner has left) |
| Time entry, timer | only the employee who registered it; other employees' entries are not visible (404) |
| Timesheet: submit | only the employee; the timesheet is visible to the employee and their approvers, to anyone else it does not exist (404) |
| Absence request: submit, withdraw | only the employee; the request is visible to the employee and their approvers, to anyone else it does not exist (404). An approver cannot withdraw it (403) |
| Timesheet, absence request: approve or reject | the employee's **approvers**: their direct manager from the organization structure while the manager is employed (not the Manager role), and on the days of an active deputy assignment also the manager's **deputy**; for an employee without a manager, HR. Nobody decides on their own requests (403) |
| Deputy assignment: create, revoke | the manager for themselves, HR for anyone; the assignment is visible to its manager, its deputy and HR, to anyone else it does not exist (404). The deputy cannot revoke it (403) |
| Leave corrections, any employee's leave and requests | HR (role) |
| Absence calendar (read only) | every signed-in user sees everyone's approved absences; only the employee, their approvers and HR see pending requests and the type of absence |
| Notification | only its recipient (marking someone else's as read: 404) |
| Settlement period: close | administrators (role) |

#### Project lifecycle

```mermaid
stateDiagram-v2
    [*] --> Active
    Active --> Closed: close
    Closed --> Active: reopen
    Active --> Archived: archive
    Closed --> Archived: archive
    Archived --> Closed: restore
```

Only members of an **active** project can register new time entries in it. Entries already
registered in a closed project stay editable, and a closed project can be reopened. An archived
project is read-only: its data, members and time entries cannot change (a timer still running in it
can only be stopped), and it does not block its name for new projects of the client.

#### Time tracking

- An entry belongs to one business day (Europe/Warsaw): it is stored as two instants
  (`started_at`, `ended_at`), and the API shows it as a date with start and end times. An end of
  00:00 means midnight at the end of the day. On the days the clocks change, the entry lasts as long
  as it really did (01:00–04:00 on 25 October is 4 hours), and a time skipped by the clocks (02:30
  on the last Sunday of March) is rejected.
- The **timer** is an entry without an end. Starting it while another timer runs stops that one
  first. When it is stopped after midnight, it is split into one entry per day.
- An employee's entries cannot overlap; entries that only touch (09:00–10:00 and 10:00–11:00) can.

#### Timesheet approval

```mermaid
stateDiagram-v2
    [*] --> Submitted: submit
    Submitted --> Approved: approve
    Submitted --> Rejected: reject (comment required)
    Rejected --> Submitted: submit again
```

- A **timesheet** is an employee's week, Monday to Sunday (by the entries' business days). It exists
  from its first submission; until then the API shows the week without a status.
- The current or a past week can be submitted, but not while a timer started in that week or
  earlier is running: stopping it would still add time to the week.
- Submitting **locks** the week: its entries cannot be added, changed, deleted or moved in or out.
  A rejection unlocks it until it is submitted again; an approval is final.
- The approver is determined when it is needed, from the current organization structure (see the
  rights table above). If an employee moves to another manager, their waiting timesheets move too.
  If nobody could approve a timesheet (no manager and no other HR employee), submitting it is
  refused, since the week would stay locked for good.
- **Notifications**: submitting notifies the approvers (the manager, or every HR employee), a
  decision notifies the employee. They are stored in the `notifications` table in the same
  transaction as the change they report, and the client polls them every 30 seconds.
- Every status change is recorded in `timesheet_history` (who, when, comment) by a trigger. Weekly
  totals come from the view `weekly_work_time` (finished entries only).

#### Settlement periods

- A **settlement period** is a calendar month. Its **working time norm** for a full-time employee
  comes from the F# library `HrSystem.LaborLaw` (art. 130 of the Labour Code): 8 hours for every
  day from Monday to Friday, minus 8 hours for every public holiday that does not fall on a Sunday.
  A Saturday holiday therefore lowers the norm even though every weekday stays a working day
  (August 2026: 21 working days, 160 hours).
- **Part-time work**: HR sets each employee's **working time fraction** (*wymiar etatu*, 1/16 to
  1/1, stored in lowest terms; default full time). Their working day is 8 hours times the fraction
  and has to be a whole number of minutes (so 1/7 is refused). Their norm is the full-time norm
  times the fraction (`WorkingTime.NormMinutes`). `GET /api/time-tracking/months/{year}/{month}`
  gives the signed-in employee their norm, the working time of their approved absences in the
  month, which lowers the time to work (art. 130 §3), and the time worked; the time tracking page
  shows it for the month of the displayed week's Thursday.
- The public holidays follow the Act of 18 January 1951 with its amendments: Epiphany since 2011,
  Christmas Eve since 2025. Easter is computed with the Meeus/Jones/Butcher algorithm, and Easter
  Monday, Pentecost and Corpus Christi are derived from it.
- An administrator **closes** a month once it has ended. Closing is final and is refused while a
  timer started in the month or earlier is running, or a timesheet of a week overlapping the month
  or an absence request with a day in it waits for a decision: any of them would change the month
  after it was closed.
- After closing, the month's time entries cannot be added, changed, deleted or moved in or out. A
  timesheet whose whole week lies in closed months cannot be submitted (its entries could not be
  corrected after a rejection anyway). A week that only starts or ends in a closed month can still
  be submitted: the entries of its closed days are locked anyway. An absence with a day in a closed
  month can neither be requested nor withdrawn.
- `GET /api/calendar/days` gives every signed-in user the working days, holidays and closed days of
  a range (at most 366 days); the time tracking week, the absence request form and the absence
  calendar use them.

#### Absences and leave

```mermaid
stateDiagram-v2
    [*] --> Pending: request
    Pending --> Approved: approve
    Pending --> Rejected: reject (comment required)
    Pending --> Cancelled: withdraw
    Approved --> Cancelled: withdraw before the first day
```

- An **absence request** has a type, a period of whole days within one calendar year, the number
  of working days in it (Monday to Friday without public holidays, from `HrSystem.LaborLaw`) and
  their **working minutes**: the employee's working day on each of them, fixed when the request is
  submitted, so a later change of the working time fraction does not change it. A period without
  working days cannot be requested. An employee's pending and approved absences do not overlap,
  and they lie within the employment.
- Every type goes through approval, by the same approvers as timesheets. Submitting notifies the
  approvers, a decision notifies the employee, and withdrawing an *approved* absence notifies the
  approvers again. A decision is final; the employee withdraws a pending request at any time and an
  approved one until the day before it starts.
- Types: **annual leave** and **leave on demand** (a part of the annual leave, at most 4 days a
  year, requested on its first day at the latest, art. 167² of the Labour Code) use the annual
  leave; **child care** (art. 188) is limited to 2 days a year; occasional leave, unpaid leave and
  sick leave have no limit here. The two yearly limits are counted in days, whatever the working
  time.
- Leave is counted in **hours** (minutes in the API and the database), as the Labour Code does
  (art. 154²): the entitlement at 8 hours a day of leave, and each absence at the employee's working
  day. A half-time employee entitled to 10 days has 80 hours, which cover 20 of their 4-hour days
  off.
- The **annual leave** of a year (`Leave.AnnualEntitlement`, art. 154–155¹ and 158):
  - 20 days, or 26 days from the day the employee's seniority reaches 10 years (prior seniority
    from HR's employee record plus the months since hiring, counted by art. 112 of the Civil Code).
  - In a year the employment starts after 1 January or ends before 31 December, proportionally:
    `annual × calendar months of employment / 12`.
  - In the year of the **first job** (a flag in the employee record), the leave accrues: 1/12 of
    the annual days for every completed month of work, computed for the day it is asked for. From
    the next year, the full amount.
  - For **part-time** work, also times the working time fraction (art. 154 §2). The result is
    rounded up to a whole day once, after both proportions (20 × 11/12 × 3/4 = 13.75 gives 14 days,
    not 15). The current fraction applies to the whole year; when it changes during the year, HR
    corrects the months before the change.
  - Plus HR's **corrections** in hours and minutes (e.g. leave carried over from the previous year,
    at most ±800 hours); they are append-only, and a mistake is undone with a reverse correction.
- **Remaining** leave = entitlement + corrections − approved − pending hours of annual leave and
  leave on demand. Pending hours count as used, so the employee cannot request the same days twice.
  A new request is refused if, on any of its later start days, the requests up to then would exceed
  what the employee is entitled to by that day (this matters while leave accrues). The check runs
  when a request is submitted, under a transaction-level advisory lock per employee and year
  (`leave_balance_lock_key`), so two concurrent requests cannot both take the last days. Approving
  does not check the balance again.

#### Absence calendar

- `GET /api/absences/calendar?from&to&teamId` gives every signed-in user the absences of a team's
  employees, or of the whole company without `teamId`, for at most 366 days. It lists everyone
  employed on at least one day of the range. Each employee comes with their absences that have a
  day in it, always as whole periods. Rejected and withdrawn requests are left out.
- **Pending requests** and the **type** of an absence (sick leave is health data) are visible only to:
  - the employee;
  - the employee's **approvers**, who decide on their requests (see the table in §2.2);
  - HR.

  Anyone else sees only approved absences, with `type: null`: that the employee will be away, not
  why. Comments and decisions are never part of the calendar.
- The page `/absence-calendar` shows one month:
  - employees in rows (grouped by team when the whole company is shown) and days in columns;
  - weekends and public holidays shaded (from `GET /api/calendar/days`);
  - approved absences filled and pending ones (for those who see them) dashed;
  - the working days each person is away.

  It starts with the user's own team. The month, the team and the "only absent" filter are kept in
  the URL. An absence opens for its employee (on their absences page) and for those who decide on it
  (on the approval page).
- The dashboard lists who in the user's team is away today. The approval page of an absence
  request lists the other absences in the employee's team during the requested period.

#### Deputies

- A **deputy assignment** names a deputy who stands in for a manager (the *principal*) from a start
  date to an end date, both included. On those days the deputy decides on the timesheets and absence
  requests of the principal's direct reports, exactly as the principal does; the principal keeps
  their rights. The deputy gets no other rights of the principal (e.g. HR or project rights), and
  only while the principal is employed.
- The manager assigns their own deputy, HR assigns anyone's. An assignment cannot start in the past,
  and the deputy has to be employed for the whole period. A principal has **one deputy at a time**;
  a deputy may stand in for several principals.
- Assignments are never changed or deleted, so they keep a record of who could decide when. The
  principal or HR **revokes** an active assignment (it ends at once) or an upcoming one (it never
  starts); a revoked assignment frees its days for another deputy.
- `Approvers` (Application/Approvals) is the only place that decides who approves: the queries of
  pending timesheets and absence requests, the decisions, the approval summary and the recipients of
  new-request notifications all go through it, so deputies apply to all of them alike.
- **Notifications**: the deputy is notified when assigned and when the assignment is revoked; the
  principal too, when HR made the change. New requests of the principal's reports notify both the
  principal and the active deputy.

### 2.3 Request processing

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser (SPA)
    participant P as nginx / Vite proxy
    participant M as ASP.NET Core middleware
    participant C as Controller
    participant S as Application service
    participant D as AppDbContext (EF Core)
    participant DB as PostgreSQL

    B->>P: GET /api/employees/me (cookie hr_system.auth)
    P->>M: forward request
    M->>M: authentication (decrypt cookie → ClaimsPrincipal)
    M->>M: authorization (fallback policy / role policy)
    M->>C: EmployeesController.GetMe()
    C->>S: EmployeeService.GetCurrentAsync()
    S->>S: ICurrentUser.EmployeeId (claim)
    S->>D: LINQ query with projection to EmployeeDto
    D->>DB: SELECT … FROM employees WHERE id = @id
    DB-->>D: row
    D-->>S: EmployeeDto
    S-->>C: EmployeeDto
    C-->>B: 200 OK (JSON)
```

Errors thrown in services are converted to [RFC 9457 problem details](https://www.rfc-editor.org/rfc/rfc9457)
by `GlobalExceptionHandler`:

| Exception                   | HTTP status                 |
|-----------------------------|-----------------------------|
| model validation (`[ApiController]`) | 400 Bad Request (with `errors`) |
| no/expired session          | 401 Unauthorized            |
| missing role / `ForbiddenAccessException` | 403 Forbidden |
| `NotFoundException`         | 404 Not Found               |
| `ConflictException` (e.g. duplicate name, team still has members) | 409 Conflict |
| `DomainException`           | 422 Unprocessable Entity    |
| PostgreSQL unique / exclusion / foreign key violation | 409 Conflict (generic message) |
| PostgreSQL CHECK violation (also raised by triggers) | 422 Unprocessable Entity (generic message) |
| any other exception         | 500 (details are logged, not returned) |

The application validates business rules first and returns a specific message. A database constraint
is normally reached only by a concurrent change, so its response deliberately reveals no SQL or
constraint names.

### 2.4 Data access

The database design (conceptual, logical and physical model, normalization, processing and
security mechanisms) is described in Polish, as section 3.1 of the course document, in
[projekt-bazy-danych.md](projekt-bazy-danych.md).

- **EF Core code-first** with migrations kept in `Infrastructure/Persistence/Migrations`; pending
  migrations are applied at startup by `DatabaseInitializer`, through the migrations connection
  (`ConnectionStrings:Migrations`) when one is configured, see [Database roles](#database-roles).
  It then seeds, with the application's own connection, roles, the
  administrator account and (optionally) demo accounts and demo data. `DemoDataSeeder` adds the
  demo data through the domain model, in one transaction, with its own clock set to when each step
  would have happened, so the database's constraints and triggers check it like any other data.
- Tables and columns use **snake_case** names (`EFCore.NamingConventions`), the PostgreSQL convention.
  ASP.NET Core Identity tables are renamed to `users`, `roles`, `user_roles`, ….
- Primary keys are **GUID v7** generated in the application: they are time-ordered (index friendly)
  and known before the row is inserted.
- `created_at` / `updated_at` of entities implementing `IAuditableEntity` are set in
  `AppDbContext.SaveChanges` using an injectable `TimeProvider` (testable clock).
- Timestamps are stored as `timestamp with time zone` (UTC). Calendar dates (hire date, leave days)
  are `date` columns (`DateOnly`). "Today" and other business dates are computed in the company's
  time zone, Europe/Warsaw (`BusinessTime`), regardless of the server's time zone.

#### Integrity rules enforced by PostgreSQL

Business rules are validated in the application, which gives clear error messages. The rules that
protect data integrity are **also** enforced by the database, so they hold for concurrent requests,
bugs and direct SQL access. Each rule is covered by a test in `HrSystem.Api.Tests/Persistence`.

| Rule | Mechanism |
|------|-----------|
| Team, position and client names are unique regardless of letter case | ICU collation `case_insensitive` (`und-u-ks-level2`, non-deterministic) on the `name` columns + unique indexes |
| Names are not blank | `CHECK (btrim(name) <> '')` on `teams`, `positions`, `clients`, `projects` |
| A project has one of the defined statuses | PostgreSQL enum type `project_status` (`active`, `closed`, `archived`), mapped from the C# enum `ProjectStatus` with Npgsql `MapEnum` |
| A client's projects have unique names, but archived projects free their names | partial unique index `ix_projects_client_id_name` on `(client_id, name) WHERE status <> 'archived'` (the column collation makes it case-insensitive) |
| Project timestamps match the status (active: none, closed: `closed_at`, archived: both, archived after closed) | `CHECK` `ck_projects_status_dates` |
| An employee is assigned to a project at most once | composite primary key `pk_project_members (project_id, employee_id)` |
| Clients with projects, project owners and members cannot be deleted | foreign keys with `ON DELETE RESTRICT` (members of a project are removed with it: `CASCADE`) |
| An employee is not their own manager | `CHECK (manager_id <> id)` – `ck_employees_manager_not_self` |
| Employment does not end before it starts | `CHECK (employment_end_date IS NULL OR employment_end_date >= hire_date)` |
| No cycles in the reporting chain (A → B → A) | trigger `trg_employees_manager_hierarchy`: a recursive CTE walks up from the new manager; a transaction-level advisory lock serializes hierarchy changes so concurrent updates cannot create a cycle together |
| Teams, positions and managers referenced by employees cannot be deleted | foreign keys with `ON DELETE RESTRICT` |
| One account per employee, unique e-mail | unique indexes `ix_users_employee_id`, `ix_employees_email` |
| An employee's time entries do not overlap, and at most one timer runs | exclusion constraint `ex_time_entries_no_overlap`: `EXCLUDE USING gist (employee_id WITH =, tstzrange(started_at, ended_at) WITH &&)` (extension `btree_gist`); a running timer has no end, so its range is unbounded and overlaps any other timer |
| A time entry ends after it starts, on the same business day | `CHECK` `ck_time_entries_period` and `ck_time_entries_single_day` (the last instant of the entry falls on the Warsaw date of its start) |
| A time entry's business day is derived from its start | stored generated column `work_date = (started_at AT TIME ZONE 'Europe/Warsaw')::date`, used by the weekly timesheet |
| Time is registered only in active projects the employee is a member of; entries of archived projects are read-only | trigger `trg_time_entries_project_rules` (raises `check_violation`); it locks the project and membership rows `FOR SHARE`, so a concurrent status or membership change waits for the entry's transaction |
| A timesheet covers a week starting on Monday; one per employee and week | `CHECK` `ck_timesheets_week_start_monday`, unique index `ix_timesheets_employee_id_week_start` |
| Timesheet statuses change only along the workflow: new timesheets are submitted, a submitted one is approved or rejected, a rejected one is submitted again | PostgreSQL enum `timesheet_status`; trigger `trg_timesheets_workflow` (raises `check_violation` `ck_timesheets_status_transition`) |
| Decision data match the status, a rejection has a comment, and nobody decides on their own timesheet | `CHECK` `ck_timesheets_decision`, `ck_timesheets_not_own_decision` |
| Entries of a submitted or approved week cannot be added, changed or deleted, and a week cannot be submitted while a timer started in it (or earlier) runs | triggers `trg_time_entries_timesheet_lock` (`ck_time_entries_timesheet_locked`) and `trg_timesheets_workflow` (`ck_timesheets_no_running_timer`). A transaction-level advisory lock per employee and week, shared for entry changes and exclusive for submitting, serializes submitting against concurrent changes of the week's entries |
| Every timesheet status change is recorded | trigger `trg_timesheets_history` inserts into `timesheet_history`; the application never writes to it |
| A notification references the record it is about | `CHECK` `ck_notifications_subject` (the timesheet for the timesheet notification types, the absence request for the absence ones, the deputy assignment for the deputy ones). It compares `type::text`, because enum values added by a migration cannot be used in the same transaction |
| A closed settlement period is a whole calendar month, and periods do not overlap (no month is closed twice) | `CHECK` `ck_closed_periods_calendar_month`; exclusion constraint `ex_closed_periods_no_overlap` (`EXCLUDE USING gist (daterange(start_date, end_date, '[]') WITH &&)`) |
| Closing is final, and waits until no timer started in or before the period runs and no timesheet of its weeks or absence request with a day in it waits for a decision | trigger `trg_closed_periods_check` (`ck_closed_periods_final` for UPDATE, DELETE and TRUNCATE; `ck_closed_periods_no_running_timer`, `ck_closed_periods_no_pending_timesheet`, `ck_closed_periods_no_pending_absence`) |
| Time entries of a closed period cannot be added, changed, deleted or moved in or out; a timesheet whose whole week lies in closed periods cannot change | triggers `trg_time_entries_closed_period` (`ck_time_entries_period_closed`) and `trg_timesheets_workflow` (`ck_timesheets_period_closed`). A transaction-level advisory lock per month, shared for entry and timesheet changes and exclusive for closing, serializes closing against concurrent changes. Months are always locked before timesheet weeks (the closed-period trigger runs first, as triggers fire in name order), so the two kinds of locks cannot deadlock |
| An employee's pending and approved absences do not overlap | exclusion constraint `ex_absence_requests_no_overlap`: `EXCLUDE USING gist (employee_id WITH =, daterange(start_date, end_date, '[]') WITH &&) WHERE (status IN ('pending', 'approved'))` |
| An absence request lies within one calendar year and its working days fit its length; its working minutes are the same on each day, at most 8 hours; decision data match the status, and nobody decides on their own request | PostgreSQL enums `absence_type`, `absence_request_status`; `CHECK` `ck_absence_requests_period`, `ck_absence_requests_working_days`, `ck_absence_requests_working_minutes`, `ck_absence_requests_decision`, `ck_absence_requests_not_own_decision` |
| Absence requests follow the workflow (new ones are pending; pending → approved, rejected or cancelled; approved → cancelled) and keep their employee, type, period and working time | trigger `trg_absence_requests_check` (`ck_absence_requests_status_transition`, `ck_absence_requests_fixed`) |
| Absences with a day in a closed period cannot be added, changed or deleted | trigger `trg_absence_requests_check` (`ck_absence_requests_period_closed`); it takes the shared month locks of the settlement periods in ascending order. Lock order: the application's leave balance lock (per employee and year), then months, then timesheet weeks |
| HR's leave corrections are append-only, non-zero, at most ±48,000 minutes (100 days of 8 hours) and have a reason; prior seniority is 0–600 months | triggers `trg_leave_adjustments_append_only`, `trg_leave_adjustments_no_truncate` (`ck_leave_adjustments_append_only`); `CHECK` `ck_leave_adjustments_minutes`, `ck_leave_adjustments_reason`, `ck_employees_prior_seniority` |
| An employee's working time is a fraction from 1/16 to 1/1 whose working day is a whole number of minutes | `CHECK` `ck_employees_working_time` |
| A principal has one deputy at a time; revoked assignments free their days | exclusion constraint `ex_deputy_assignments_no_overlap`: `EXCLUDE USING gist (principal_id WITH =, daterange(start_date, end_date, '[]') WITH &&) WHERE (revoked_at IS NULL)` |
| Nobody is their own deputy, an assignment does not end before it starts, and a revocation records who and when | `CHECK` `ck_deputy_assignments_not_self`, `ck_deputy_assignments_period`, `ck_deputy_assignments_revocation` |
| Deputy assignments are never changed or deleted; the only change is revoking one, once | triggers `trg_deputy_assignments_check` (UPDATE, DELETE) and `trg_deputy_assignments_no_truncate` (`ck_deputy_assignments_fixed`) |

#### Database roles

The API works with least privilege: it can change data, but not the schema. The script
`db/init/01-roles.sh` creates the roles when the Docker database volume is created; the migration
`AddDatabaseRoles` grants their privileges.

| Role | Login | Purpose |
|------|-------|---------|
| `hr_owner` | no | owns the database and every object the migrations create |
| `hr_migrator` | yes | member of `hr_owner`; its sessions act as `hr_owner` (`ALTER ROLE … SET role`). Used only to apply migrations (`ConnectionStrings:Migrations`) |
| `hr_app` | no | `SELECT`, `INSERT`, `UPDATE`, `DELETE` on the tables, without DDL and `TRUNCATE`. What the triggers forbid is not granted either: `timesheet_history` is read-only (its trigger function is `SECURITY DEFINER`), `leave_adjustments` and `closed_periods` are append-only, and absence requests, timesheets and deputy assignments cannot be deleted |
| `hr_api` | yes | member of `hr_app`; the API's connection (`ConnectionStrings:Database`) |
| `hr_readonly` | no | `SELECT` only; can be granted to a login for reports |
| `hr` (`POSTGRES_USER`) | yes | the superuser, for administration and backups |

Only `hr_app` and `hr_readonly` (and the owner) may connect to the database, and nobody else may
create objects in it. Default privileges give tables from later migrations the same grants; an
append-only table needs its own `REVOKE` in its migration. Without a migrations connection (e.g. a
developer's own PostgreSQL), the API migrates through its only connection, as before.

### 2.5 Tests

`HrSystem.Api.Tests` contains integration tests that run the real API in memory
(`WebApplicationFactory`) against a **real PostgreSQL 17** database:

- [Testcontainers](https://dotnet.testcontainers.org/) starts one PostgreSQL container (same image
  as in `docker-compose.yml`) per test run. The container runs the same `db/init/01-roles.sh`. Each
  test class gets its own empty database on it, owned by `hr_owner`. The API migrates it as
  `hr_migrator` and seeds and serves it as `hr_api`, through the same code path as in production.
  So every test also checks that the application's privileges are enough. Test classes
  are isolated from each other and run in parallel.
- API tests (`AuthTests`, `EmployeesTests`, …) send HTTP requests with a session cookie and check
  status codes, problem details and JSON contracts.
- Database tests (`Persistence/`) check what only PostgreSQL can show: all migrations apply and match
  the EF Core model, and integrity rules (unique indexes, foreign keys, CHECK and exclusion
  constraints, triggers) are enforced by the database itself. `DatabaseAssert.RejectsAsync`
  asserts that PostgreSQL rejected a change with a given SQLSTATE and constraint name.
  `DatabaseRolesTests` checks the roles: `hr_api` cannot change the schema or the history
  (`insufficient_privilege`), and the owner owns every object. Changes `hr_api` has no privilege
  for go through `factory.ExecuteAsOwnerAsync`, to show that the triggers stop them for the owner too.
- Time-dependent features (the timer) use the factory's `TestClock`, which replaces the API's
  `TimeProvider`. It only moves forward, so sign-in cookies stay valid.
- `HrSystem.LaborLaw.Tests` (F#, xUnit + [FsCheck](https://fscheck.github.io/FsCheck/)) checks the
  labour law library against known dates and norms, and with properties over random years and
  periods: norms add up over adjacent periods, a week without holidays has 40 hours, a Saturday
  holiday lowers the norm but not the working days. For leave, over random employments: the
  entitlement stays between 0 and 26 days, never decreases during a year, accrual never exceeds
  proration, and a year split between two employers gives 20–21 days in total.

The EF Core in-memory provider is deliberately not used, because it ignores constraints, transactions
and SQL translation, so it would hide exactly the errors these tests are meant to catch.

## 3. Security

| Requirement (2.3.3)                 | Implementation |
|-------------------------------------|----------------|
| Authentication required             | Fallback authorization policy requires an authenticated user on every endpoint; only `login`, `logout` and `/health` are `[AllowAnonymous]`. |
| Passwords stored only as hashes     | ASP.NET Core Identity `PasswordHasher` (PBKDF2 with HMAC-SHA512, random salt). Minimum length 8 with character class rules. |
| Brute-force protection              | Account lockout for 15 minutes after 5 failed sign-in attempts. |
| Role-based access control           | Roles `Employee`, `Manager`, `Hr`, `Admin` (a user can have several). Endpoint-level checks via policies (`[Authorize(Policy = Policies.Hr)]`); data-level checks (e.g. "a manager sees only their subordinates") in application services via `ICurrentUser`. |
| Session handling                    | Encrypted `HttpOnly`, `SameSite=Strict` cookie (8 h, sliding). Not readable by JavaScript (XSS cannot steal it) and not sent on cross-site requests (CSRF). Marked `Secure` when the request came over HTTPS. Every minute the cookie is checked against the database (`SecurityStampValidator`), so a changed security stamp ends the session. |
| Former employees                    | An account whose employee's employment has ended (after `employment_end_date`) cannot sign in, and its open sessions end at the next cookie check (`AppSignInManager`). The password is checked first, so the "account inactive" answer reveals nothing without it. |
| HTTPS                               | TLS is terminated by the reverse proxy (nginx / load balancer); the API honours `X-Forwarded-Proto` and sends HSTS outside Development. |
| Validation on client and server     | HTML5/Mantine form validation in the SPA, data annotations + domain invariants on the server. |
| No information leakage              | Unexpected errors return a generic 500 problem response; details are only logged. |
| Least privilege in the database     | The API connects as `hr_api`, which cannot change the schema, empty tables, disable triggers or rewrite history; migrations use a separate role (see [Database roles](#database-roles)). |
| Audit log                           | Planned together with HR data and permission management (milestones 2–3). |
| Backups                             | PostgreSQL data lives in the `db-data` volume; backup and restore with `pg_dump` / `pg_restore` (see README). |

The frontend hides menu items and pages the user has no role for (`RequireRole`, filtered
navigation), but this is only a usability feature: the backend enforces every rule independently.

## 4. Frontend

```
src/
  api/         fetch wrapper (ApiError + problem details), TanStack Query client
  auth/        AuthProvider/useAuth, route guards (RequireAuth, RequireRole), roles
  layout/      application shell and navigation (menu definition)
  pages/       generic pages: login, dashboard, 403, 404, error boundary, placeholders
  features/    one folder per module: API calls, query keys, pages and components
  router.tsx   route table
```

- **Server state** is managed by TanStack Query (caching, loading/error states, invalidation).
  The signed-in user is the `['auth', 'me']` query; a 401 from any request clears it, which makes
  `RequireAuth` redirect to the login page.
- **Navigation** (`layout/navigation.ts`) is the single source of truth for modules: label, path,
  icon, required roles and milestone. It drives the menu, the dashboard tiles and the routes, so a
  module's visibility rules are defined in one place. "Do zatwierdzenia" is shown by the server's
  approval summary (`isApprover`), not by a role, since approval rights come from the organization
  structure.
- Data changed by other people (notifications, the approval summary) is polled. A new notification
  also refreshes the time tracking and approval queries, so an open page shows the new state.
- **UI**: Mantine component library (forms, tables, dates, notifications), Polish user interface.

## 5. Deployment

```mermaid
flowchart LR
    browser([Browser]) -- ":8080" --> web
    subgraph compose[docker compose]
        web[web<br/>nginx + React build] -- "/api → :8080" --> api[api<br/>ASP.NET Core]
        api -- ":5432" --> db[(db<br/>PostgreSQL 17)]
        db --- vol[(volume db-data)]
    end
```

Configuration follows the standard ASP.NET Core model (`appsettings.json` →
`appsettings.{Environment}.json` → environment variables), so the same image runs in every
environment. Secrets (the passwords of the three database logins, the administrator password) are
provided via environment variables (`.env`). The database logins and their passwords are created
with the `db-data` volume, so changing them later needs `ALTER ROLE` or a new volume.

## 6. Adding a new module (checklist)

1. **Domain** – entities and business rules in `HrSystem.Domain/<Module>`.
2. **Infrastructure** – `DbSet` in `AppDbContext` (+ `IAppDbContext`), an
   `IEntityTypeConfiguration` in `Persistence/Configurations`, then a migration. New tables get
   the `hr_app` privileges by default; for an append-only table the migration also revokes
   `UPDATE`/`DELETE` from `hr_app`.
3. **Application** – DTOs and a `<Module>Service` registered in `AddApplication()`; enforce
   data-level permissions here using `ICurrentUser`.
4. **Api** – controller under `api/<module>` with the appropriate `[Authorize(Policy = …)]`.
5. **Tests** – integration tests in `HrSystem.Api.Tests`: API behaviour and permissions, plus tests
   in `Persistence/` for every database constraint the module adds.
6. **Frontend** – `features/<module>/` (API + pages), register the page in `router.tsx`; the menu
   entry already exists in `layout/navigation.ts`.
