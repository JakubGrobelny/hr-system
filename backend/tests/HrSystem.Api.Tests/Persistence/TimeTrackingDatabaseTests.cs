using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

// Inside the namespace, so they take precedence over the API response records with the same names.
using Client = HrSystem.Domain.Projects.Client;
using Employee = HrSystem.Domain.Employees.Employee;
using Project = HrSystem.Domain.Projects.Project;
using TimeEntry = HrSystem.Domain.TimeTracking.TimeEntry;

/// <summary>Integrity rules of time entries, enforced by PostgreSQL.</summary>
public sealed class TimeTrackingDatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    private static readonly DateTimeOffset Nine = DateTimeOffset.Parse("2026-12-07T08:00:00Z"); // 09:00 in Warsaw

    [Fact]
    public async Task WorkDate_IsTheStartDateInWarsaw()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();
        var entry = new TimeEntry(employeeId, projectId, "Praca", DateTimeOffset.Parse("2026-03-14T23:30:00Z"), DateTimeOffset.Parse("2026-03-15T00:30:00Z"));
        await AddAsync(entry);

        var workDate = await factory.ExecuteDbContextAsync(db =>
            db.TimeEntries.Where(e => e.Id == entry.Id).Select(e => e.WorkDate).SingleAsync());

        Assert.Equal(new DateOnly(2026, 3, 15), workDate);
    }

    [Fact]
    public async Task OverlappingEntries_OfOneEmployee_AreRejected()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();
        await AddAsync(new TimeEntry(employeeId, projectId, "Praca", Nine, Nine.AddHours(2)));

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ExclusionViolation, () =>
            AddAsync(new TimeEntry(employeeId, projectId, "Praca", Nine.AddHours(1), Nine.AddHours(3))));

        Assert.Equal("ex_time_entries_no_overlap", error.ConstraintName);
    }

    [Fact]
    public async Task SecondRunningTimer_IsRejected()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();
        await AddAsync(new TimeEntry(employeeId, projectId, "Praca", Nine, endedAt: null));

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ExclusionViolation, () =>
            AddAsync(new TimeEntry(employeeId, projectId, "Praca", Nine.AddDays(1), endedAt: null)));

        Assert.Equal("ex_time_entries_no_overlap", error.ConstraintName);
    }

    [Fact]
    public async Task Entry_CrossingMidnightInWarsaw_IsRejected()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();

        // 22:00–01:00 in Warsaw. Ending exactly at midnight would be accepted.
        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new TimeEntry(employeeId, projectId, "Praca", Nine.AddHours(13), Nine.AddHours(16))));

        Assert.Equal("ck_time_entries_single_day", error.ConstraintName);
    }

    [Fact]
    public async Task Entry_EndingBeforeItStarts_IsRejected()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();
        var entry = new TimeEntry(employeeId, projectId, "Praca", Nine, Nine.AddHours(1));
        await AddAsync(entry);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"UPDATE time_entries SET ended_at = started_at - interval '1 hour' WHERE id = {entry.Id}")));

        Assert.Equal("ck_time_entries_period", error.ConstraintName);
    }

    [Fact]
    public async Task Entry_InProjectTheEmployeeIsNotAssignedTo_IsRejected()
    {
        var (_, projectId) = await AddMemberOfActiveProjectAsync();
        var outsider = await AddEmployeeAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new TimeEntry(outsider.Id, projectId, "Praca", Nine, Nine.AddHours(1))));

        Assert.Equal("ck_time_entries_project_member", error.ConstraintName);
    }

    [Fact]
    public async Task NewEntry_InClosedProject_IsRejected()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();
        await ChangeStatusAsync(projectId, ProjectStatus.Closed);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new TimeEntry(employeeId, projectId, "Praca", Nine, Nine.AddHours(1))));

        Assert.Equal("ck_time_entries_project_active", error.ConstraintName);
    }

    [Fact]
    public async Task Entry_OfArchivedProject_CannotBeChanged()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();
        var entry = new TimeEntry(employeeId, projectId, "Praca", Nine, Nine.AddHours(1));
        await AddAsync(entry);
        await ChangeStatusAsync(projectId, ProjectStatus.Archived);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"DELETE FROM time_entries WHERE id = {entry.Id}")));

        Assert.Equal("ck_time_entries_project_not_archived", error.ConstraintName);
    }

    [Fact]
    public async Task RunningTimer_InArchivedProject_CanStillBeStopped()
    {
        var (employeeId, projectId) = await AddMemberOfActiveProjectAsync();
        var timer = new TimeEntry(employeeId, projectId, "Praca", Nine, endedAt: null);
        await AddAsync(timer);
        await ChangeStatusAsync(projectId, ProjectStatus.Archived);

        await factory.ExecuteDbContextAsync(async db =>
        {
            var running = await db.TimeEntries.SingleAsync(e => e.Id == timer.Id);
            running.Stop(Nine.AddHours(1));
            await db.SaveChangesAsync();
        });

        var endedAt = await factory.ExecuteDbContextAsync(db =>
            db.TimeEntries.Where(e => e.Id == timer.Id).Select(e => e.EndedAt).SingleAsync());
        Assert.Equal(Nine.AddHours(1), endedAt);
    }

    private async Task<(Guid EmployeeId, Guid ProjectId)> AddMemberOfActiveProjectAsync()
    {
        var employee = await AddEmployeeAsync();
        var client = new Client($"Klient {Guid.NewGuid():N}");
        await AddAsync(client);
        var project = new Project($"Projekt {Guid.NewGuid():N}", null, client.Id, employee.Id);
        project.AddMember(employee.Id, DateTimeOffset.UtcNow);
        await AddAsync(project);
        return (employee.Id, project.Id);
    }

    private Task ChangeStatusAsync(Guid projectId, ProjectStatus status) =>
        factory.ExecuteDbContextAsync(async db =>
        {
            var project = await db.Projects.SingleAsync(p => p.Id == projectId);
            project.ChangeStatus(status, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        });

    private async Task<Employee> AddEmployeeAsync()
    {
        var employee = new Employee("Test", "Pracownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2024, 1, 1));
        await AddAsync(employee);
        return employee;
    }

    private Task AddAsync(object entity) =>
        factory.ExecuteDbContextAsync(db =>
        {
            db.Add(entity);
            return db.SaveChangesAsync();
        });
}
