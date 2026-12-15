using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Domain.SettlementPeriods;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

// Inside the namespace, so they take precedence over the API response records with the same names.
using Client = HrSystem.Domain.Projects.Client;
using Employee = HrSystem.Domain.Employees.Employee;
using Project = HrSystem.Domain.Projects.Project;
using TimeEntry = HrSystem.Domain.TimeTracking.TimeEntry;
using Timesheet = HrSystem.Domain.TimeTracking.Timesheet;

/// <summary>
/// Rules of settlement periods enforced by PostgreSQL: closed periods are whole months that do not
/// overlap and cannot change, closing waits until the period is finished, and closing locks the
/// period's time entries and timesheets. A closed month stays closed and the tests share the
/// class's database, so each test has its own months of 2024.
/// </summary>
public sealed class SettlementPeriodDatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task ClosedPeriod_ThatIsNotACalendarMonth_IsRejected()
    {
        var people = await AddPeopleAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO closed_periods (id, start_date, end_date, closed_at, closed_by_id)
             VALUES ({Guid.CreateVersion7()}, {new DateOnly(2024, 1, 2)}, {new DateOnly(2024, 2, 1)}, now(), {people.ManagerId})
             """));

        Assert.Equal("ck_closed_periods_calendar_month", error.ConstraintName);
    }

    [Fact]
    public async Task ClosingAMonthTwice_IsRejected()
    {
        var people = await AddPeopleAsync();
        await CloseAsync(2024, 2, people.ManagerId);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ExclusionViolation, () =>
            CloseAsync(2024, 2, people.ManagerId));

        Assert.Equal("ex_closed_periods_no_overlap", error.ConstraintName);
    }

    [Fact]
    public async Task ClosedPeriod_CannotBeChangedOrDeleted()
    {
        var people = await AddPeopleAsync();
        var period = await CloseAsync(2024, 3, people.ManagerId);

        var changed = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"UPDATE closed_periods SET closed_at = now() WHERE id = {period.Id}"));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"DELETE FROM closed_periods WHERE id = {period.Id}"));
        var truncated = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"TRUNCATE closed_periods"));

        Assert.All([changed, deleted, truncated], error => Assert.Equal("ck_closed_periods_final", error.ConstraintName));
    }

    [Fact]
    public async Task EntriesOfClosedPeriod_CannotBeAddedChangedOrDeleted()
    {
        var people = await AddPeopleAsync();
        // 15 April 2024, 09:00 in Warsaw.
        var nine = DateTimeOffset.Parse("2024-04-15T07:00:00Z");
        var entry = new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", nine, nine.AddHours(1));
        var mayEntry = new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", nine.AddDays(22), nine.AddDays(22).AddHours(1));
        // 30 April, 23:30 in Warsaw: 21:30 UTC, so the day is taken in Warsaw time, not UTC.
        var lateEntry = new TimeEntry(
            people.EmployeeId, people.ProjectId, "Praca", DateTimeOffset.Parse("2024-04-30T21:30:00Z"), DateTimeOffset.Parse("2024-04-30T21:45:00Z"));
        await AddAsync(entry);
        await AddAsync(mayEntry);
        await AddAsync(lateEntry);
        await CloseAsync(2024, 4, people.ManagerId);

        var added = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", nine.AddDays(1), nine.AddDays(1).AddHours(1))));
        var changed = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE time_entries SET description = 'Inna praca' WHERE id = {entry.Id}"));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"DELETE FROM time_entries WHERE id = {lateEntry.Id}"));
        var movedOut = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE time_entries SET started_at = started_at + interval '21 days', ended_at = ended_at + interval '21 days' WHERE id = {entry.Id}"));
        var movedIn = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE time_entries SET started_at = started_at - interval '14 days', ended_at = ended_at - interval '14 days' WHERE id = {mayEntry.Id}"));

        Assert.All([added, changed, deleted, movedOut, movedIn], error => Assert.Equal("ck_time_entries_period_closed", error.ConstraintName));

        // May stays open.
        await ExecuteSqlAsync($"UPDATE time_entries SET description = 'Inna praca' WHERE id = {mayEntry.Id}");
    }

    [Fact]
    public async Task Closing_WhileTimerStartedInOrBeforeThePeriodRuns_IsRejected()
    {
        var people = await AddPeopleAsync();
        var timer = new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", DateTimeOffset.Parse("2024-06-28T07:00:00Z"), endedAt: null);
        await AddAsync(timer);

        try
        {
            var june = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => CloseAsync(2024, 6, people.ManagerId));
            var july = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => CloseAsync(2024, 7, people.ManagerId));
            await CloseAsync(2024, 5, people.ManagerId);

            Assert.All([june, july], error => Assert.Equal("ck_closed_periods_no_running_timer", error.ConstraintName));
        }
        finally
        {
            // The running timer would block closing every later month in the other tests.
            await ExecuteSqlAsync($"DELETE FROM time_entries WHERE id = {timer.Id}");
        }
    }

    [Fact]
    public async Task Closing_WhileTimesheetOfThePeriodWaitsForDecision_IsRejected()
    {
        var people = await AddPeopleAsync();
        // The week from 30 September to 6 October 2024 overlaps both months.
        await AddAsync(new Timesheet(people.EmployeeId, new DateOnly(2024, 9, 30), DateTimeOffset.Parse("2024-10-07T08:00:00Z")));

        var september = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => CloseAsync(2024, 9, people.ManagerId));
        var october = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => CloseAsync(2024, 10, people.ManagerId));

        Assert.All([september, october], error => Assert.Equal("ck_closed_periods_no_pending_timesheet", error.ConstraintName));
    }

    [Fact]
    public async Task TimesheetOfAWeekInClosedPeriods_CannotChange()
    {
        var people = await AddPeopleAsync();
        await CloseAsync(2024, 11, people.ManagerId);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new Timesheet(people.EmployeeId, new DateOnly(2024, 11, 11), DateTimeOffset.Parse("2024-12-02T08:00:00Z"))));
        // The week from 25 November to 1 December ends in an open month: it can still be submitted.
        await AddAsync(new Timesheet(people.EmployeeId, new DateOnly(2024, 11, 25), DateTimeOffset.Parse("2024-12-02T08:00:00Z")));

        Assert.Equal("ck_timesheets_period_closed", error.ConstraintName);
    }

    private sealed record People(Guid EmployeeId, Guid ManagerId, Guid ProjectId);

    /// <summary>A new employee and their manager; the employee is a member of a new active project.</summary>
    private async Task<People> AddPeopleAsync()
    {
        var manager = new Employee("Test", "Kierownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2020, 1, 1));
        await AddAsync(manager);
        var employee = new Employee("Test", "Pracownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2020, 1, 1));
        employee.ReportTo(manager.Id);
        await AddAsync(employee);

        var client = new Client($"Klient {Guid.NewGuid():N}");
        await AddAsync(client);
        var project = new Project($"Projekt {Guid.NewGuid():N}", null, client.Id, manager.Id);
        project.AddMember(employee.Id, DateTimeOffset.UtcNow);
        await AddAsync(project);

        return new People(employee.Id, manager.Id, project.Id);
    }

    private async Task<ClosedPeriod> CloseAsync(int year, int month, Guid closedById)
    {
        var period = new ClosedPeriod(year, month, closedById, DateTimeOffset.UtcNow);
        await AddAsync(period);
        return period;
    }

    private Task ExecuteSqlAsync(FormattableString sql) =>
        factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(sql));

    // For changes the application's role has no privilege for (DatabaseRolesTests): the trigger
    // stops them even for the owner.
    private Task ExecuteSqlAsOwnerAsync(FormattableString sql) =>
        factory.ExecuteAsOwnerAsync(db => db.Database.ExecuteSqlAsync(sql));

    private Task AddAsync(object entity) =>
        factory.ExecuteDbContextAsync(db =>
        {
            db.Add(entity);
            return db.SaveChangesAsync();
        });
}
