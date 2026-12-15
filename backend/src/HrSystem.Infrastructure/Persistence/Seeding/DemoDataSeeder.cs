using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Approvals;
using HrSystem.Domain.Employees;
using HrSystem.Domain.Notifications;
using HrSystem.Domain.Organization;
using HrSystem.Domain.Projects;
using HrSystem.Domain.SettlementPeriods;
using HrSystem.Domain.TimeTracking;
using HrSystem.LaborLaw;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HrSystem.Infrastructure.Persistence.Seeding;

/// <summary>
/// Sample data to demonstrate the application with: an organization of ten people in four teams,
/// clients and projects, about ten weeks of time entries with their timesheets, absences, deputies,
/// notifications and closed settlement periods. Dates are relative to the day it runs, so the data
/// always looks current.
/// <para>
/// It goes through the domain model in the order the application would (a request is inserted as
/// pending and approved afterwards, a month is closed last), so the database's constraints and
/// triggers check it like any other data. Its own clock is set to when each step would have
/// happened, so that the timestamps look real. Everything is one transaction: either all of it is
/// added, or nothing.
/// </para>
/// </summary>
public sealed class DemoDataSeeder(
    DbContextOptions<AppDbContext> options,
    TimeProvider timeProvider,
    ILogger<DemoDataSeeder> logger)
{
    /// <summary>How many full weeks before the current one have time entries and timesheets.</summary>
    private const int Weeks = 10;

    private const string Katarzyna = "katarzyna.zielinska@hr.local";
    private const string Anna = "hr@hr.local";
    private const string Piotr = "manager@hr.local";
    private const string Ewa = "ewa.lewandowska@hr.local";
    private const string Jan = "employee@hr.local";
    private const string Magdalena = "magdalena.wojcik@hr.local";
    private const string Tomasz = "tomasz.kaminski@hr.local";
    private const string Krzysztof = "krzysztof.wozniak@hr.local";
    private const string Michal = "michal.dabrowski@hr.local";
    private const string Agnieszka = "agnieszka.szymanska@hr.local";

    /// <summary>
    /// The accounts the demo organization adds to the demo users (hr@, manager@ and employee@), with
    /// the same password. Krzysztof started his first job four months ago, so his leave accrues.
    /// </summary>
    internal static IReadOnlyList<SeedUser> Accounts(DateOnly today) =>
    [
        new(Katarzyna, "Katarzyna", "Zielińska", [Roles.Employee, Roles.Manager], new DateOnly(2018, 5, 2)),
        new(Ewa, "Ewa", "Lewandowska", [Roles.Employee, Roles.Manager], new DateOnly(2020, 1, 13)),
        new(Magdalena, "Magdalena", "Wójcik", [Roles.Employee], new DateOnly(2022, 3, 1)),
        new(Tomasz, "Tomasz", "Kamiński", [Roles.Employee], new DateOnly(2021, 10, 4)),
        new(Krzysztof, "Krzysztof", "Woźniak", [Roles.Employee], FirstOfMonth(today.AddMonths(-4))),
        new(Michal, "Michał", "Dąbrowski", [Roles.Employee], new DateOnly(2023, 6, 1)),
        new(Agnieszka, "Agnieszka", "Szymańska", [Roles.Employee], new DateOnly(2024, 2, 1)),
    ];

    /// <summary>Adds the demo data; the accounts of <see cref="Accounts"/> and the demo users have to exist.</summary>
    /// <param name="adminEmail">The administrator who closes the settlement periods; none are closed without one.</param>
    public async Task SeedAsync(string adminEmail, CancellationToken cancellationToken)
    {
        var clock = new SeedClock(timeProvider.GetUtcNow());
        await using var db = new AppDbContext(options, clock);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var run = new Run(db, clock, timeProvider.GetBusinessToday(), cancellationToken);
        await run.SeedAsync(adminEmail);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Seeded demo data: {TimeEntries} time entries, {Timesheets} timesheets, {Absences} absence requests",
            run.TimeEntries, run.Timesheets, run.Absences);
    }

    private static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>The time the seeding context stamps changes with: when the step being saved would have happened.</summary>
    private sealed class SeedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset RealNow { get; } = now;

        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>A project someone works in: its share of their time (relative weight) and what they do in it.</summary>
    private sealed record Allocation(Project Project, int Weight, string[] Descriptions);

    /// <summary>An absence request with when it was submitted and decided; not decided without <paramref name="DecidedBy"/>.</summary>
    private sealed record PlannedAbsence(
        AbsenceRequest Request, DateTimeOffset SubmittedAt, string? DecidedBy, DateTimeOffset DecidedAt, string? Rejection);

    private sealed class Run(AppDbContext db, SeedClock clock, DateOnly today, CancellationToken cancellationToken)
    {
        // Fixed, so that every run with the same dates gives the same data.
        private readonly Random _random = new(2026);
        private readonly List<PlannedAbsence> _absences = [];
        private readonly Dictionary<Employee, Allocation[]> _allocations = [];
        private Dictionary<string, Employee> _people = null!;

        private readonly DateOnly _currentMonday = BusinessTime.StartOfWeek(today);
        private DateOnly PreviousMonday => _currentMonday.AddDays(-7);
        private DateOnly FirstMonday => _currentMonday.AddDays(-7 * Weeks);

        /// <summary>The migration project has entries for five weeks, and is closed on the Monday after.</summary>
        private DateOnly MigrationEnd => FirstMonday.AddDays(7 * 5);

        private Project _portal = null!;
        private Project _migration = null!;
        private Project _mobile = null!;
        private Project _company = null!;

        public int TimeEntries { get; private set; }

        public int Timesheets { get; private set; }

        public int Absences => _absences.Count;

        private Employee this[string email] => _people[email];

        public async Task SeedAsync(string adminEmail)
        {
            _people = await db.Employees.ToDictionaryAsync(e => e.Email, cancellationToken);

            await SeedOrganizationAsync();
            await SeedProjectsAsync();
            PlanAbsences();
            await SeedTimeEntriesAsync();
            await SeedTimesheetsAsync();
            await SeedAbsencesAsync();
            await SeedDeputiesAsync();
            await SeedLeaveAdjustmentsAsync();
            await CloseMigrationProjectAsync();

            if (_people.TryGetValue(adminEmail.Trim().ToLowerInvariant(), out var admin))
            {
                await CloseSettlementPeriodsAsync(admin);
            }
        }

        private async Task SeedOrganizationAsync()
        {
            var board = new Team("Zarząd", "Dyrekcja firmy.");
            var hr = new Team("Kadry", "Sprawy pracownicze, rekrutacja i administracja.");
            var backend = new Team("Zespół Backend", "Portal klienta, integracje i infrastruktura.");
            var mobile = new Team("Zespół Mobile", "Aplikacje mobilne i projektowanie interfejsów.");
            db.Teams.AddRange(board, hr, backend, mobile);

            var director = new Position("Dyrektor operacyjny");
            var hrSpecialist = new Position("Specjalista ds. kadr");
            var lead = new Position("Kierownik zespołu");
            var developer = new Position("Programista");
            var tester = new Position("Tester");
            var devOps = new Position("Inżynier DevOps");
            var designer = new Position("Projektant UX");
            db.Positions.AddRange(director, hrSpecialist, lead, developer, tester, devOps, designer);

            void Place(string email, Team team, Position position, string? managerEmail)
            {
                this[email].AssignTo(team.Id, position.Id);
                this[email].ReportTo(managerEmail is null ? null : this[managerEmail].Id);
            }

            Place(Katarzyna, board, director, null);
            Place(Anna, hr, hrSpecialist, Katarzyna);
            Place(Piotr, backend, lead, Katarzyna);
            Place(Ewa, mobile, lead, Katarzyna);
            Place(Jan, backend, developer, Piotr);
            Place(Magdalena, backend, developer, Piotr);
            Place(Tomasz, backend, tester, Piotr);
            Place(Krzysztof, backend, devOps, Piotr);
            Place(Michal, mobile, developer, Ewa);
            Place(Agnieszka, mobile, designer, Ewa);

            // Seniority from earlier employers gives Katarzyna 26 days of leave; Krzysztof's leave accrues.
            this[Katarzyna].SetLeaveSeniority(priorSeniorityMonths: 96, isFirstJob: false);
            this[Krzysztof].SetLeaveSeniority(priorSeniorityMonths: 0, isFirstJob: true);
            this[Magdalena].SetWorkingTime(3, 4);
            this[Agnieszka].SetWorkingTime(1, 2);

            await SaveAtAsync(At(FirstMonday.AddDays(-30), 9));
        }

        private async Task SeedProjectsAsync()
        {
            var logistics = new Client("Bałtycka Logistyka Sp. z o.o.");
            var health = new Client("Zdrowie Plus Sp. z o.o.");
            var company = new Client("Projekty wewnętrzne");
            db.Clients.AddRange(logistics, health, company);

            _portal = new Project(
                "Portal klienta", "Portal, w którym klienci zamawiają transport i śledzą przesyłki.", logistics.Id, this[Piotr].Id);
            _migration = new Project(
                "Migracja systemu magazynowego", "Przeniesienie danych ze starego systemu magazynowego do nowej bazy.", logistics.Id, this[Piotr].Id);
            _mobile = new Project(
                "Aplikacja mobilna dla pacjentów", "Rezerwacja wizyt, wyniki badań i przypomnienia o lekach.", health.Id, this[Ewa].Id);
            _company = new Project(
                "Sprawy wewnętrzne", "Rekrutacja, szkolenia, utrzymanie infrastruktury i administracja.", company.Id, this[Katarzyna].Id);
            var campaign = new Project(
                $"Kampania świąteczna {today.Year - 1}", "Strona z promocją świąteczną.", health.Id, this[Ewa].Id);
            db.Projects.AddRange(_portal, _migration, _mobile, _company, campaign);

            var setup = At(FirstMonday.AddDays(-28), 10);
            void Members(Project project, params string[] emails)
            {
                foreach (var email in emails)
                {
                    project.AddMember(this[email].Id, setup);
                }
            }

            Members(_portal, Piotr, Jan, Magdalena, Tomasz, Krzysztof, Katarzyna);
            Members(_migration, Piotr, Jan);
            Members(_mobile, Ewa, Michal, Agnieszka, Tomasz);
            Members(_company, Katarzyna, Anna, Piotr, Ewa, Krzysztof);
            Members(campaign, Ewa, Agnieszka, Michal);
            await SaveAtAsync(setup);

            campaign.ChangeStatus(ProjectStatus.Archived, At(FirstMonday.AddDays(-27), 15));
            await SaveAtAsync(At(FirstMonday.AddDays(-27), 15));

            string[] portal = ["Moduł zamówień transportu", "Integracja z API przewoźników", "Śledzenie przesyłek na mapie", "Poprawki po testach", "Code review", "Planowanie sprintu"];
            string[] migration = ["Skrypty migracji danych", "Weryfikacja stanów magazynowych", "Mapowanie kodów produktów"];
            string[] mobile = ["Ekran rezerwacji wizyt", "Przypomnienia o lekach", "Wyniki badań", "Poprawki po testach", "Code review"];
            _allocations[this[Jan]] = [new(_portal, 3, portal), new(_migration, 2, migration)];
            _allocations[this[Magdalena]] = [new(_portal, 1, portal)];
            _allocations[this[Tomasz]] = [new(_portal, 2, ["Testy regresyjne", "Testy API", "Zgłaszanie błędów", "Automatyzacja testów"]), new(_mobile, 1, ["Testy na urządzeniach", "Testy dostępności"])];
            _allocations[this[Krzysztof]] = [new(_portal, 1, ["Konfiguracja środowiska testowego", "Monitoring", "Wdrożenie na produkcję"]), new(_company, 1, ["Utrzymanie CI/CD", "Kopie zapasowe", "Szkolenie wewnętrzne"])];
            _allocations[this[Piotr]] = [new(_portal, 2, ["Spotkanie z klientem", "Planowanie sprintu", "Code review"]), new(_migration, 1, ["Plan migracji", "Spotkanie z klientem"]), new(_company, 1, ["Rekrutacja – rozmowy techniczne", "Spotkania zespołu"])];
            _allocations[this[Ewa]] = [new(_mobile, 2, ["Spotkanie z klientem", "Planowanie sprintu", "Code review"]), new(_company, 1, ["Rekrutacja – rozmowy techniczne", "Spotkania zespołu"])];
            _allocations[this[Michal]] = [new(_mobile, 1, mobile)];
            _allocations[this[Agnieszka]] = [new(_mobile, 1, ["Projekt UI – kalendarz wizyt", "Makiety ekranów", "Badania z użytkownikami", "Projekt ikon"])];
            _allocations[this[Anna]] = [new(_company, 1, ["Sprawy kadrowe", "Rekrutacja", "Ewidencja urlopów", "Onboarding nowych pracowników"])];
            _allocations[this[Katarzyna]] = [new(_company, 2, ["Planowanie budżetu", "Spotkania zarządu", "Rekrutacja"]), new(_portal, 1, ["Spotkanie z klientem"])];
        }

        /// <summary>
        /// The absences, decided where they would have been by now; added after the time entries,
        /// which leave their days free.
        /// </summary>
        private void PlanAbsences()
        {
            // Past: a few days of Jan's leave, Tomasz's sick leave last week, Agnieszka's occasional leave.
            Request(Jan, AbsenceType.AnnualLeave, Period(FirstMonday.AddDays(22), 2), null,
                At(FirstMonday.AddDays(8), 10), Piotr, At(FirstMonday.AddDays(8), 14));
            Request(Tomasz, AbsenceType.SickLeave, Period(PreviousMonday.AddDays(1), 2), "Zwolnienie lekarskie (L4).",
                At(PreviousMonday.AddDays(1), 8), Piotr, At(PreviousMonday.AddDays(1), 12));
            Request(Agnieszka, AbsenceType.OccasionalLeave, Period(FirstMonday.AddDays(30), 1), "Ślub brata.",
                At(FirstMonday.AddDays(17), 10), Ewa, At(FirstMonday.AddDays(18), 9));

            // Now: Magdalena is on leave this week; Ewa from two days ago, with Piotr as her deputy.
            Request(Magdalena, AbsenceType.AnnualLeave, WithinYear(_currentMonday, _currentMonday.AddDays(6)), "Urlop wypoczynkowy.",
                At(_currentMonday.AddDays(-21), 11), Piotr, At(_currentMonday.AddDays(-20), 9));
            Request(Ewa, AbsenceType.AnnualLeave, WithinYear(today.AddDays(-2), today.AddDays(2)), "Zastępuje mnie Piotr Nowak.",
                At(today.AddDays(-12), 10), Katarzyna, At(today.AddDays(-11), 9));

            // Future: approved leave of Piotr and Anna, a rejected one of Agnieszka, and three requests waiting.
            Request(Piotr, AbsenceType.AnnualLeave, Period(today.AddDays(14), 5), "Zastępuje mnie Tomasz Kamiński.",
                At(today.AddDays(-10), 10), Katarzyna, At(today.AddDays(-9), 9));
            Request(Anna, AbsenceType.AnnualLeave, Period(today.AddDays(35), 3), null,
                At(today.AddDays(-3), 12), Katarzyna, At(today.AddDays(-2), 9));
            Request(Agnieszka, AbsenceType.UnpaidLeave, Period(today.AddDays(28), 3), "Sprawy rodzinne.",
                At(today.AddDays(-6), 10), Ewa, At(today.AddDays(-5), 15),
                rejection: "W tym terminie wdrażamy aplikację u klienta – wybierz proszę inny termin.");
            Request(Jan, AbsenceType.AnnualLeave, Period(today.AddDays(21), 5), "Wyjazd w góry.",
                At(today.AddDays(-1), 16), decidedBy: null, decidedAt: default);
            Request(Michal, AbsenceType.ChildCareLeave, Period(today.AddDays(7), 1), "Opieka nad synem.",
                At(today.AddDays(-1), 9), decidedBy: null, decidedAt: default);
            Request(Krzysztof, AbsenceType.OnDemandLeave, Period(today, 1), null,
                At(today, 7, 30), decidedBy: null, decidedAt: default);
        }

        private void Request(
            string email,
            AbsenceType type,
            (DateOnly Start, DateOnly End) period,
            string? comment,
            DateTimeOffset submittedAt,
            string? decidedBy,
            DateTimeOffset decidedAt,
            string? rejection = null)
        {
            var employee = this[email];
            var workingTime = new WorkingTimeFraction(employee.WorkingTimeNumerator, employee.WorkingTimeDenominator);
            var absence = new AbsenceRequest(
                employee.Id,
                type,
                period.Start,
                period.End,
                Leave.WorkingDays(period.Start, period.End),
                Leave.Minutes(period.Start, period.End, workingTime),
                comment);
            _absences.Add(new PlannedAbsence(absence, submittedAt, decidedBy, decidedAt, rejection));
        }

        private PlannedAbsence LeaveOf(string email) => _absences.Single(a => a.Request.EmployeeId == this[email].Id);

        private bool IsAway(Employee employee, DateOnly day) =>
            _absences.Exists(a => a.Request.EmployeeId == employee.Id
                                  && a.Rejection is null
                                  && a.Request.StartDate <= day
                                  && day <= a.Request.EndDate);

        /// <summary>
        /// Every working day before today, everyone's working time (8 hours times their fraction)
        /// split into two or three entries, with a half-hour break after the first.
        /// </summary>
        private async Task SeedTimeEntriesAsync()
        {
            for (var day = FirstMonday; day < today; day = day.AddDays(1))
            {
                if (!PolishCalendar.IsWorkingDay(day))
                {
                    continue;
                }

                foreach (var (employee, allocations) in _allocations)
                {
                    if (day < employee.HireDate || IsAway(employee, day))
                    {
                        continue;
                    }

                    var available = allocations.Where(a => a.Project != _migration || day < MigrationEnd).ToArray();
                    foreach (var (start, end) in DayBlocks(employee.DailyMinutes))
                    {
                        var allocation = Pick(available);
                        db.TimeEntries.Add(new TimeEntry(
                            employee.Id,
                            allocation.Project.Id,
                            allocation.Descriptions[_random.Next(allocation.Descriptions.Length)],
                            BusinessTime.AtBusinessTime(day, start),
                            BusinessTime.AtBusinessTime(day, end)));
                        TimeEntries++;
                    }
                }

                await SaveAtAsync(At(day, 17, 45));
            }
        }

        private IEnumerable<(TimeOnly Start, TimeOnly End)> DayBlocks(int dailyMinutes)
        {
            var start = new TimeOnly(8, 0).AddMinutes(30 * _random.Next(0, 3));
            var lengths = new List<int>();
            if (dailyMinutes >= 360)
            {
                var first = 30 * _random.Next(4, 8);
                var rest = dailyMinutes - first;
                lengths.Add(first);
                if (rest >= 180 && _random.Next(2) == 0)
                {
                    var second = 30 * _random.Next(2, rest / 30 - 1);
                    lengths.Add(second);
                    rest -= second;
                }

                lengths.Add(rest);
            }
            else
            {
                lengths.Add(dailyMinutes / 2);
                lengths.Add(dailyMinutes - dailyMinutes / 2);
            }

            for (var i = 0; i < lengths.Count; i++)
            {
                var end = start.AddMinutes(lengths[i]);
                yield return (start, end);
                // A break after the first entry of a full day.
                start = i == 0 && dailyMinutes >= 360 ? end.AddMinutes(30) : end;
            }
        }

        private Allocation Pick(Allocation[] allocations)
        {
            var ticket = _random.Next(allocations.Sum(a => a.Weight));
            foreach (var allocation in allocations)
            {
                ticket -= allocation.Weight;
                if (ticket < 0)
                {
                    return allocation;
                }
            }

            return allocations[^1];
        }

        /// <summary>
        /// Every week with entries is submitted on its Friday evening and decided on the next Monday.
        /// Last week, some still wait (Jan, Magdalena, Michał, Agnieszka) and Krzysztof's was
        /// rejected; Jan's of three weeks ago was rejected, corrected and approved.
        /// </summary>
        private async Task SeedTimesheetsAsync()
        {
            var weeksWithEntries = await db.TimeEntries
                .Select(e => new { e.EmployeeId, e.WorkDate })
                .Distinct()
                .ToListAsync(cancellationToken);
            var timesheets = weeksWithEntries
                .Select(e => (e.EmployeeId, Week: BusinessTime.StartOfWeek(e.WorkDate)))
                .Distinct()
                .Where(w => w.Week < _currentMonday)
                .OrderBy(w => w.Week)
                .ThenBy(w => w.EmployeeId)
                .Select(w => new Timesheet(w.EmployeeId, w.Week, At(w.Week.AddDays(4), 18, _random.Next(0, 4) * 15)))
                .ToList();
            db.Timesheets.AddRange(timesheets);
            await SaveAtAsync(At(PreviousMonday.AddDays(4), 18));
            Timesheets = timesheets.Count;

            var waiting = new[] { Jan, Magdalena, Michal, Agnieszka }.Select(e => this[e].Id).ToHashSet();
            var corrected = timesheets.Single(t => t.EmployeeId == this[Jan].Id && t.WeekStart == _currentMonday.AddDays(-21));
            var rejected = timesheets.Single(t => t.EmployeeId == this[Krzysztof].Id && t.WeekStart == PreviousMonday);

            foreach (var timesheet in timesheets)
            {
                var employee = _people.Values.Single(e => e.Id == timesheet.EmployeeId);
                var approver = employee.ManagerId ?? this[Anna].Id;
                var decidedAt = At(timesheet.WeekStart.AddDays(7), 10, _random.Next(0, 8) * 15);
                var isLastWeek = timesheet.WeekStart == PreviousMonday;

                if (isLastWeek && waiting.Contains(employee.Id))
                {
                    db.Notifications.Add(Notification.AboutTimesheet(
                        approver, NotificationType.TimesheetSubmitted, employee.Id, timesheet.Id, timesheet.SubmittedAt));
                }
                else if (timesheet == rejected)
                {
                    timesheet.Reject(approver, "Wpisy z czwartku przypisz do projektu Sprawy wewnętrzne, nie do Portalu klienta.", decidedAt);
                    db.Notifications.Add(Notification.AboutTimesheet(
                        employee.Id, NotificationType.TimesheetRejected, approver, timesheet.Id, decidedAt));
                }
                else if (timesheet == corrected)
                {
                    timesheet.Reject(approver, "Wpisy z wtorku dotyczą migracji – przenieś je do projektu Migracja systemu magazynowego.", decidedAt);
                    Read(Notification.AboutTimesheet(employee.Id, NotificationType.TimesheetRejected, approver, timesheet.Id, decidedAt));
                }
                else
                {
                    timesheet.Approve(approver, decidedAt);
                    if (timesheet.WeekStart >= PreviousMonday.AddDays(-7))
                    {
                        var notification = Notification.AboutTimesheet(
                            employee.Id, NotificationType.TimesheetApproved, approver, timesheet.Id, decidedAt);
                        if (isLastWeek)
                        {
                            db.Notifications.Add(notification);
                        }
                        else
                        {
                            Read(notification);
                        }
                    }
                }
            }

            await SaveAtAsync(At(_currentMonday, 12));

            var resubmittedAt = corrected.DecidedAt!.Value.AddHours(4);
            corrected.Resubmit(resubmittedAt);
            await SaveAtAsync(resubmittedAt);
            var approvedAt = resubmittedAt.AddHours(18);
            corrected.Approve(this[Piotr].Id, approvedAt);
            Read(Notification.AboutTimesheet(this[Jan].Id, NotificationType.TimesheetApproved, this[Piotr].Id, corrected.Id, approvedAt));
            await SaveAtAsync(approvedAt);
        }

        /// <summary>Each request is submitted, and then decided, at its own time, as through the application.</summary>
        private async Task SeedAbsencesAsync()
        {
            foreach (var (absence, submittedAt, decidedBy, _, _) in _absences.OrderBy(a => a.SubmittedAt))
            {
                db.AbsenceRequests.Add(absence);
                var employee = _people.Values.Single(e => e.Id == absence.EmployeeId);
                foreach (var approverId in ApproversOn(employee, BusinessTime.ToBusinessDateTime(submittedAt).Date))
                {
                    var notification = Notification.AboutAbsenceRequest(
                        approverId, NotificationType.AbsenceRequested, employee.Id, absence.Id, submittedAt);
                    if (decidedBy is null)
                    {
                        db.Notifications.Add(notification);
                    }
                    else
                    {
                        Read(notification);
                    }
                }

                await SaveAtAsync(submittedAt);
            }

            foreach (var (absence, _, decidedBy, decidedAt, rejection) in _absences.Where(a => a.DecidedBy is not null).OrderBy(a => a.DecidedAt))
            {
                var approverId = this[decidedBy!].Id;
                if (rejection is null)
                {
                    absence.Approve(approverId, decidedAt);
                }
                else
                {
                    absence.Reject(approverId, rejection, decidedAt);
                }

                var notification = Notification.AboutAbsenceRequest(
                    absence.EmployeeId,
                    rejection is null ? NotificationType.AbsenceApproved : NotificationType.AbsenceRejected,
                    approverId,
                    absence.Id,
                    decidedAt);
                if (rejection is null && absence.StartDate < today)
                {
                    Read(notification);
                }
                else
                {
                    db.Notifications.Add(notification);
                }

                await SaveAtAsync(decidedAt);
            }
        }

        /// <summary>The manager, and Piotr while he stands in for Ewa; HR for Katarzyna, who has no manager.</summary>
        private IEnumerable<Guid> ApproversOn(Employee employee, DateOnly day)
        {
            if (employee.ManagerId is not { } managerId)
            {
                yield return this[Anna].Id;
                yield break;
            }

            yield return managerId;
            var ewasLeave = LeaveOf(Ewa).Request;
            if (managerId == this[Ewa].Id && ewasLeave.StartDate <= day && day <= ewasLeave.EndDate)
            {
                yield return this[Piotr].Id;
            }
        }

        /// <summary>Piotr stands in for Ewa during her leave, and Tomasz will for Piotr during his.</summary>
        private async Task SeedDeputiesAsync()
        {
            foreach (var (principal, deputy) in new[] { (Ewa, Piotr), (Piotr, Tomasz) })
            {
                var (leave, _, _, decidedAt, _) = LeaveOf(principal);
                var assignedAt = decidedAt.AddHours(1);
                var assignment = new DeputyAssignment(
                    this[principal].Id, this[deputy].Id, leave.StartDate, leave.EndDate, this[principal].Id, assignedAt);
                db.DeputyAssignments.Add(assignment);
                db.Notifications.Add(Notification.AboutDeputyAssignment(
                    this[deputy].Id, NotificationType.DeputyAssigned, this[principal].Id, assignment.Id, assignedAt));
                await SaveAtAsync(assignedAt);
            }
        }

        private async Task SeedLeaveAdjustmentsAsync()
        {
            var enteredAt = Earliest(At(new DateOnly(today.Year, 1, 2), 10), At(today, 8));
            foreach (var (email, days) in new[] { (Jan, 3), (Katarzyna, 5) })
            {
                db.LeaveAdjustments.Add(new LeaveAdjustment(
                    this[email].Id,
                    today.Year,
                    days * Employee.MinutesPerFullDay,
                    $"Urlop zaległy z {today.Year - 1} r.",
                    this[Anna].Id,
                    enteredAt));
            }

            await SaveAtAsync(enteredAt);
        }

        private async Task CloseMigrationProjectAsync()
        {
            var closedAt = At(MigrationEnd, 9);
            _migration.ChangeStatus(ProjectStatus.Closed, closedAt);
            await SaveAtAsync(closedAt);
        }

        /// <summary>Every month with entries that ended before the previous one, closed ten days after its end.</summary>
        private async Task CloseSettlementPeriodsAsync(Employee admin)
        {
            var lastClosed = FirstOfMonth(today.AddMonths(-2));
            for (var month = FirstOfMonth(FirstMonday); month <= lastClosed; month = month.AddMonths(1))
            {
                var closedAt = At(month.AddMonths(1).AddDays(9), 12);
                db.ClosedPeriods.Add(new ClosedPeriod(month.Year, month.Month, admin.Id, closedAt));
                await SaveAtAsync(closedAt);
            }
        }

        private void Read(Notification notification)
        {
            notification.MarkRead(Earliest(notification.CreatedAt.AddHours(2), clock.RealNow));
            db.Notifications.Add(notification);
        }

        /// <summary>
        /// The period of <paramref name="workingDays"/> working days from the first one on or after
        /// <paramref name="from"/>; moved to the next year if it would cross into it.
        /// </summary>
        private static (DateOnly Start, DateOnly End) Period(DateOnly from, int workingDays)
        {
            var start = from;
            while (!PolishCalendar.IsWorkingDay(start))
            {
                start = start.AddDays(1);
            }

            var end = start;
            for (var counted = 1; counted < workingDays;)
            {
                end = end.AddDays(1);
                if (PolishCalendar.IsWorkingDay(end))
                {
                    counted++;
                }
            }

            return end.Year == start.Year ? (start, end) : Period(new DateOnly(end.Year, 1, 1), workingDays);
        }

        /// <summary>
        /// The days from <paramref name="start"/> to <paramref name="end"/> that lie in today's year,
        /// with at least one working day.
        /// </summary>
        private (DateOnly Start, DateOnly End) WithinYear(DateOnly start, DateOnly end)
        {
            var (first, last) = (new DateOnly(today.Year, 1, 1), new DateOnly(today.Year, 12, 31));
            start = start < first ? first : start;
            end = end > last ? last : end;
            while (Leave.WorkingDays(start, end) == 0)
            {
                end = end.AddDays(1);
            }

            return (start, end);
        }

        /// <summary>A moment of a business day, but never later than now.</summary>
        private DateTimeOffset At(DateOnly day, int hour, int minute = 0) =>
            Earliest(BusinessTime.AtBusinessTime(day, new TimeOnly(hour, 0).AddMinutes(minute)), clock.RealNow);

        private static DateTimeOffset Earliest(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

        private async Task SaveAtAsync(DateTimeOffset when)
        {
            clock.Now = when;
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
