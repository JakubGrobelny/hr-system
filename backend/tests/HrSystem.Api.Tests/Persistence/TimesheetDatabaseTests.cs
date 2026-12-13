using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Domain.TimeTracking;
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
/// Rules of weekly timesheets enforced by PostgreSQL: the approval workflow, the lock of submitted
/// weeks, the status history and the weekly_work_time view.
/// </summary>
public sealed class TimesheetDatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    private static readonly DateOnly Week = new(2026, 11, 30);

    // Monday of the week, 09:00 in Warsaw.
    private static readonly DateTimeOffset Nine = DateTimeOffset.Parse("2026-11-30T08:00:00Z");

    [Fact]
    public async Task Timesheet_NotStartingOnMonday_IsRejected()
    {
        var people = await AddPeopleAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO timesheets (id, employee_id, week_start, status, submitted_at, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.EmployeeId}, {Week.AddDays(1)}, 'submitted', now(), now())
             """));

        Assert.Equal("ck_timesheets_week_start_monday", error.ConstraintName);
    }

    [Fact]
    public async Task SecondTimesheet_ForTheSameWeek_IsRejected()
    {
        var people = await AddPeopleAsync();
        await AddAsync(new Timesheet(people.EmployeeId, Week, Nine));

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.UniqueViolation, () =>
            AddAsync(new Timesheet(people.EmployeeId, Week, Nine)));

        Assert.Equal("ix_timesheets_employee_id_week_start", error.ConstraintName);
    }

    [Fact]
    public async Task Rejection_WithoutComment_IsRejected()
    {
        var people = await AddPeopleAsync();
        var timesheet = new Timesheet(people.EmployeeId, Week, Nine);
        await AddAsync(timesheet);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE timesheets SET status = 'rejected', decided_at = now(), decided_by_id = {people.ManagerId} WHERE id = {timesheet.Id}"));

        Assert.Equal("ck_timesheets_decision", error.ConstraintName);
    }

    [Fact]
    public async Task Decision_OnOwnTimesheet_IsRejected()
    {
        var people = await AddPeopleAsync();
        var timesheet = new Timesheet(people.EmployeeId, Week, Nine);
        await AddAsync(timesheet);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE timesheets SET status = 'approved', decided_at = now(), decided_by_id = employee_id WHERE id = {timesheet.Id}"));

        Assert.Equal("ck_timesheets_not_own_decision", error.ConstraintName);
    }

    [Fact]
    public async Task ApprovedTimesheet_CannotGoBack()
    {
        var people = await AddPeopleAsync();
        var timesheet = new Timesheet(people.EmployeeId, Week, Nine);
        timesheet.Approve(people.ManagerId, Nine.AddDays(7));

        var inserted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => AddAsync(timesheet));
        Assert.Equal("ck_timesheets_status_transition", inserted.ConstraintName);

        var submitted = new Timesheet(people.EmployeeId, Week, Nine);
        await AddAsync(submitted);
        await ExecuteSqlAsync(
            $"UPDATE timesheets SET status = 'approved', decided_at = now(), decided_by_id = {people.ManagerId} WHERE id = {submitted.Id}");

        var reopened = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE timesheets SET status = 'submitted', decided_at = NULL, decided_by_id = NULL WHERE id = {submitted.Id}"));
        Assert.Equal("ck_timesheets_status_transition", reopened.ConstraintName);
    }

    [Fact]
    public async Task Submitting_WhileTimerStartedInTheWeekRuns_IsRejected()
    {
        var people = await AddPeopleAsync();
        await AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine.AddDays(2), endedAt: null));

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new Timesheet(people.EmployeeId, Week, Nine.AddDays(3))));

        Assert.Equal("ck_timesheets_no_running_timer", error.ConstraintName);
    }

    [Fact]
    public async Task EntriesOfSubmittedWeek_CannotBeAddedChangedOrDeleted()
    {
        var people = await AddPeopleAsync();
        var entry = new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine, Nine.AddHours(1));
        // Later in the day than entry, so that moving it a week back does not make them overlap.
        var nextWeekEntry = new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine.AddDays(7).AddHours(2), Nine.AddDays(7).AddHours(3));
        await AddAsync(entry);
        await AddAsync(nextWeekEntry);
        await AddAsync(new Timesheet(people.EmployeeId, Week, Nine.AddDays(5)));

        var added = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine.AddDays(1), Nine.AddDays(1).AddHours(1))));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"DELETE FROM time_entries WHERE id = {entry.Id}"));
        var movedIn = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE time_entries SET started_at = started_at - interval '7 days', ended_at = ended_at - interval '7 days' WHERE id = {nextWeekEntry.Id}"));

        Assert.All([added, deleted, movedIn], error => Assert.Equal("ck_time_entries_timesheet_locked", error.ConstraintName));
    }

    [Fact]
    public async Task RejectedTimesheet_UnlocksTheEntries()
    {
        var people = await AddPeopleAsync();
        var timesheet = new Timesheet(people.EmployeeId, Week, Nine);
        await AddAsync(timesheet);
        await UpdateTimesheetAsync(timesheet.Id, t => t.Reject(people.ManagerId, "Popraw opis.", Nine.AddDays(1)));

        await AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine, Nine.AddHours(1)));

        var count = await factory.ExecuteDbContextAsync(db => db.TimeEntries.CountAsync(e => e.EmployeeId == people.EmployeeId));
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task StatusChanges_AreRecordedInTheHistory()
    {
        var people = await AddPeopleAsync();
        var timesheet = new Timesheet(people.EmployeeId, Week, Nine);
        await AddAsync(timesheet);
        await UpdateTimesheetAsync(timesheet.Id, t => t.Reject(people.ManagerId, "Popraw opis.", Nine.AddDays(1)));
        await UpdateTimesheetAsync(timesheet.Id, t => t.Resubmit(Nine.AddDays(2)));

        var history = await factory.ExecuteDbContextAsync(db => db.TimesheetHistory
            .Where(h => h.TimesheetId == timesheet.Id)
            .OrderBy(h => h.Id)
            .Select(h => new { h.Status, h.ChangedAt, h.ChangedById, h.Comment })
            .ToListAsync());

        Assert.Equal(
            [
                new { Status = TimesheetStatus.Submitted, ChangedAt = Nine, ChangedById = people.EmployeeId, Comment = (string?)null },
                new { Status = TimesheetStatus.Rejected, ChangedAt = Nine.AddDays(1), ChangedById = people.ManagerId, Comment = (string?)"Popraw opis." },
                new { Status = TimesheetStatus.Submitted, ChangedAt = Nine.AddDays(2), ChangedById = people.EmployeeId, Comment = (string?)null },
            ],
            history);
    }

    [Fact]
    public async Task WeeklyWorkTime_SumsFinishedEntriesPerWeek()
    {
        var people = await AddPeopleAsync();
        await AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine, Nine.AddHours(2)));
        await AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine.AddDays(6), Nine.AddDays(6).AddMinutes(30)));
        await AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine.AddDays(7), Nine.AddDays(7).AddHours(1)));
        await AddAsync(new TimeEntry(people.EmployeeId, people.ProjectId, "Praca", Nine.AddDays(8), endedAt: null));

        var weeks = await factory.ExecuteDbContextAsync(db => db.WeeklyWorkTimes
            .Where(w => w.EmployeeId == people.EmployeeId)
            .OrderBy(w => w.WeekStart)
            .Select(w => new { w.WeekStart, w.EntryCount, w.TotalSeconds })
            .ToListAsync());

        Assert.Equal(
            [
                new { WeekStart = Week, EntryCount = 2, TotalSeconds = 9000L },
                new { WeekStart = Week.AddDays(7), EntryCount = 1, TotalSeconds = 3600L },
            ],
            weeks);
    }

    [Fact]
    public async Task Notification_WithoutTheRecordItIsAbout_IsRejected()
    {
        var people = await AddPeopleAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO notifications (id, recipient_id, type, actor_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.ManagerId}, 'timesheet_submitted', {people.EmployeeId}, now())
             """));

        Assert.Equal("ck_notifications_subject", error.ConstraintName);
    }

    private sealed record People(Guid EmployeeId, Guid ManagerId, Guid ProjectId);

    /// <summary>A new employee and their manager; the employee is a member of a new active project.</summary>
    private async Task<People> AddPeopleAsync()
    {
        var manager = new Employee("Test", "Kierownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2024, 1, 1));
        await AddAsync(manager);
        var employee = new Employee("Test", "Pracownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2024, 1, 1));
        employee.ReportTo(manager.Id);
        await AddAsync(employee);

        var client = new Client($"Klient {Guid.NewGuid():N}");
        await AddAsync(client);
        var project = new Project($"Projekt {Guid.NewGuid():N}", null, client.Id, manager.Id);
        project.AddMember(employee.Id, DateTimeOffset.UtcNow);
        await AddAsync(project);

        return new People(employee.Id, manager.Id, project.Id);
    }

    private Task UpdateTimesheetAsync(Guid id, Action<Timesheet> change) =>
        factory.ExecuteDbContextAsync(async db =>
        {
            change(await db.Timesheets.SingleAsync(t => t.Id == id));
            await db.SaveChangesAsync();
        });

    private Task ExecuteSqlAsync(FormattableString sql) =>
        factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(sql));

    private Task AddAsync(object entity) =>
        factory.ExecuteDbContextAsync(db =>
        {
            db.Add(entity);
            return db.SaveChangesAsync();
        });
}
