using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Api.Tests;

// Inside the namespace, so it takes precedence over the API response record HrSystem.Api.Tests.TimeEntry.
using DomainTimeEntry = HrSystem.Domain.TimeTracking.TimeEntry;

/// <summary>
/// Settlement periods: month norms, closing a month and what closing locks. A closed month stays
/// closed and the tests share the class's database, so each test has its own months of 2025:
/// January (closed week), March (closing rules), April (pending timesheet), May–July (running
/// timer), August–September (locked entries), October–November (calendar).
/// </summary>
public sealed class SettlementPeriodsTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task GetYear_ShowsTheWorkingTimeNormOfEachMonth()
    {
        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);

        var periods = await admin.GetSettlementPeriodsAsync(2026);

        Assert.Equal(Enumerable.Range(1, 12), periods.Select(p => p.Month));
        var august = periods[7];
        Assert.Equal((new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31)), (august.StartDate, august.EndDate));
        // 15 August is a Saturday: every weekday is a working day, but the norm is 8 hours lower.
        Assert.Equal((21, 160), (august.WorkingDays, august.NormHours));
        Assert.Equal([new Holiday(new DateOnly(2026, 8, 15), "Wniebowzięcie Najświętszej Maryi Panny")], august.Holidays);
        Assert.Equal(2008, periods.Sum(p => p.NormHours));
    }

    [Fact]
    public async Task Close_RequiresAnEndedMonthThatIsNotClosedYet()
    {
        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);
        var today = factory.Clock.GetBusinessToday();

        var currentMonth = (await admin.GetSettlementPeriodsAsync(today.Year))[today.Month - 1];
        var current = await admin.CloseSettlementPeriodAsync(today.Year, today.Month);
        var invalidMonth = await admin.CloseSettlementPeriodAsync(2025, 13);
        var unsupportedYear = await admin.CloseSettlementPeriodAsync(1980, 1);
        var first = await admin.CloseSettlementPeriodAsync(2025, 3);
        var second = await admin.CloseSettlementPeriodAsync(2025, 3);

        Assert.False(currentMonth.CanClose);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, current.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalidMonth.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unsupportedYear.StatusCode);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task SettlementPeriods_AreForAdministratorsOnly()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);

        Assert.Equal(HttpStatusCode.Forbidden, (await hr.CloseSettlementPeriodAsync(2025, 5)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync("/api/admin/settlement-periods/2025")).StatusCode);
    }

    [Fact]
    public async Task Close_LocksTheTimeEntriesOfTheMonth()
    {
        var team = await ArrangeAsync();
        var august = await team.Employee.CreateTimeEntryAsync(team.ProjectId, new DateOnly(2025, 8, 14), new TimeOnly(9, 0), new TimeOnly(12, 0));
        var september = await team.Employee.CreateTimeEntryAsync(team.ProjectId, new DateOnly(2025, 9, 1), new TimeOnly(9, 0), new TimeOnly(12, 0));
        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);
        var adminId = (await admin.GetCurrentUserAsync()).EmployeeId;

        var closed = await (await admin.CloseSettlementPeriodAsync(2025, 8)).ReadAsAsync<SettlementPeriod>();

        Assert.NotNull(closed.ClosedAt);
        Assert.Equal(adminId, closed.ClosedBy!.Id);
        Assert.False(closed.CanClose);

        var added = await team.Employee.PostTimeEntryAsync(team.ProjectId, new DateOnly(2025, 8, 20), new TimeOnly(9, 0), new TimeOnly(10, 0));
        var changed = await team.Employee.PutTimeEntryAsync(august.Id, team.ProjectId, new DateOnly(2025, 8, 14), new TimeOnly(9, 0), new TimeOnly(11, 0));
        var deleted = await team.Employee.DeleteAsync($"/api/time-tracking/entries/{august.Id}");
        var movedIn = await team.Employee.PutTimeEntryAsync(september.Id, team.ProjectId, new DateOnly(2025, 8, 29), new TimeOnly(9, 0), new TimeOnly(12, 0));
        var stored = await team.Employee.GetFromJsonAsync<TimeEntry>($"/api/time-tracking/entries/{august.Id}");
        var nextMonth = await team.Employee.PostTimeEntryAsync(team.ProjectId, new DateOnly(2025, 9, 2), new TimeOnly(9, 0), new TimeOnly(10, 0));

        Assert.All([added, changed, deleted, movedIn], response => Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode));
        Assert.False(stored!.IsEditable);
        Assert.Equal(HttpStatusCode.Created, nextMonth.StatusCode);
    }

    [Fact]
    public async Task Close_WaitsUntilTheTimesheetsOfTheMonthAreDecided()
    {
        var team = await ArrangeAsync();
        var timesheet = await (await team.Employee.SubmitTimesheetAsync(new DateOnly(2025, 4, 7))).ReadAsAsync<Timesheet>();
        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);

        var whilePending = await admin.CloseSettlementPeriodAsync(2025, 4);
        var april = (await admin.GetSettlementPeriodsAsync(2025))[3];
        (await team.Manager.ApproveTimesheetAsync(timesheet.Id!.Value)).EnsureSuccessStatusCode();
        var afterDecision = await admin.CloseSettlementPeriodAsync(2025, 4);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, whilePending.StatusCode);
        Assert.Equal((1, false), (april.PendingTimesheets, april.CanClose));
        Assert.Equal(HttpStatusCode.OK, afterDecision.StatusCode);
    }

    [Fact]
    public async Task Close_WaitsUntilTimersStartedInTheMonthOrEarlierAreStopped()
    {
        var team = await ArrangeAsync();
        // The API starts timers only now; one started in June 2025 is added directly.
        var timer = new DomainTimeEntry(team.EmployeeId, team.ProjectId, "Praca", DateTimeOffset.Parse("2025-06-10T07:00:00Z"), endedAt: null);
        await factory.ExecuteDbContextAsync(db =>
        {
            db.TimeEntries.Add(timer);
            return db.SaveChangesAsync();
        });

        try
        {
            var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);

            var june = await admin.CloseSettlementPeriodAsync(2025, 6);
            var july = await admin.CloseSettlementPeriodAsync(2025, 7);
            var may = await admin.CloseSettlementPeriodAsync(2025, 5);
            var periods = await admin.GetSettlementPeriodsAsync(2025);

            Assert.Equal(HttpStatusCode.UnprocessableEntity, june.StatusCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, july.StatusCode);
            Assert.Equal(HttpStatusCode.OK, may.StatusCode);
            Assert.Equal((1, false), (periods[5].RunningTimers, periods[5].CanClose));
        }
        finally
        {
            // The running timer would block closing every later month in the other tests.
            await factory.ExecuteDbContextAsync(db => db.TimeEntries.Where(e => e.Id == timer.Id).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public async Task Submit_AWeekOfAClosedMonth_Returns422()
    {
        var team = await ArrangeAsync();
        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);
        (await admin.CloseSettlementPeriodAsync(2025, 1)).EnsureSuccessStatusCode();

        var response = await team.Employee.SubmitTimesheetAsync(new DateOnly(2025, 1, 13));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("closed", (await response.Content.ReadFromJsonAsync<Problem>())!.Detail);
    }

    [Fact]
    public async Task CalendarDays_ShowHolidaysAndClosedPeriods()
    {
        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);
        (await admin.CloseSettlementPeriodAsync(2025, 10)).EnsureSuccessStatusCode();
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var christmas = await employee.GetCalendarDaysAsync(new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 27));
        var monthEnd = await employee.GetCalendarDaysAsync(new DateOnly(2025, 10, 30), new DateOnly(2025, 11, 2));
        var tooLong = await employee.GetAsync("/api/calendar/days?from=2025-01-01&to=2026-06-30");

        Assert.Equal(
            [
                new CalendarDay(new DateOnly(2026, 12, 23), IsWorkingDay: true, Holiday: null, IsPeriodClosed: false),
                new CalendarDay(new DateOnly(2026, 12, 24), IsWorkingDay: false, "Wigilia Bożego Narodzenia", IsPeriodClosed: false),
                new CalendarDay(new DateOnly(2026, 12, 25), IsWorkingDay: false, "Boże Narodzenie", IsPeriodClosed: false),
                new CalendarDay(new DateOnly(2026, 12, 26), IsWorkingDay: false, "Drugi dzień Bożego Narodzenia", IsPeriodClosed: false),
                new CalendarDay(new DateOnly(2026, 12, 27), IsWorkingDay: false, Holiday: null, IsPeriodClosed: false),
            ],
            christmas);
        Assert.Equal([true, true, false, false], monthEnd.Select(day => day.IsPeriodClosed));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    private sealed record TeamSetup(HttpClient Employee, Guid EmployeeId, HttpClient Manager, Guid ProjectId);

    /// <summary>
    /// A new employee reporting to a new manager, both signed in; the employee is a member of a new
    /// active project owned by the manager.
    /// </summary>
    private async Task<TeamSetup> ArrangeAsync()
    {
        var manager = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Manager));
        var employee = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var managerId = (await manager.GetCurrentUserAsync()).EmployeeId;
        var employeeId = (await employee.GetCurrentUserAsync()).EmployeeId;
        await factory.SetManagerAsync(employeeId, managerId);

        var project = await manager.CreateProjectAsync();
        (await manager.AddProjectMembersAsync(project.Id, employeeId)).EnsureSuccessStatusCode();

        return new TeamSetup(employee, employeeId, manager, project.Id);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
