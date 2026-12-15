using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common;
using HrSystem.Infrastructure;
using HrSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HrSystem.Api.Tests;

/// <summary>
/// The demo data (Seed:DemoData), which the API adds on startup like in development. It goes
/// through the database's constraints and triggers, so these tests show that it passes them, and
/// that the application shows it as intended. Its dates are relative to the day it is added, so
/// the derived classes add it on days that need special care.
/// </summary>
public class DemoDataTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    private const string Magdalena = "magdalena.wojcik@hr.local";
    private const string Agnieszka = "agnieszka.szymanska@hr.local";

    /// <summary>When the API starts and adds the data; null: now.</summary>
    protected virtual DateTimeOffset? StartAt(DateOnly today) => null;

    protected static DateOnly Next(DateOnly today, DayOfWeek dayOfWeek) =>
        today.AddDays(((int)dayOfWeek - (int)today.DayOfWeek + 6) % 7 + 1);

    [Fact]
    public async Task DemoData_IsAddedOnce_AndShowsWorkInProgress()
    {
        if (StartAt(factory.Clock.GetBusinessToday()) is { } start)
        {
            factory.Clock.Advance(start - factory.Clock.GetUtcNow());
        }

        await using var demo = factory.WithWebHostBuilder(b => b.UseSetting("Seed:DemoData", "true"));
        var today = factory.Clock.GetBusinessToday();
        var previousMonday = BusinessTime.StartOfWeek(today).AddDays(-7);
        var manager = await SignInAsync(demo, HrSystemApiFactory.ManagerEmail);
        var employee = await SignInAsync(demo, HrSystemApiFactory.EmployeeEmail);
        var admin = await SignInAsync(demo, HrSystemApiFactory.AdminEmail);
        await demo.Services.InitializeDatabaseAsync();

        var counts = await ExecuteDbContextAsync(demo, async db => new
        {
            Teams = await db.Teams.CountAsync(),
            Projects = await db.Projects.CountAsync(),
            Employees = await db.Employees.CountAsync(),
        });
        var partTimeEntries = await ExecuteDbContextAsync(demo, db => db.TimeEntries
            .Where(e => db.Employees.Any(x => x.Id == e.EmployeeId && (x.Email == Magdalena || x.Email == Agnieszka)))
            .Select(e => new { e.EmployeeId, e.WorkDate, e.StartedAt, e.EndedAt })
            .ToListAsync());
        var dailyMinutes = partTimeEntries
            .GroupBy(e => (e.EmployeeId, e.WorkDate))
            .Select(g => g.Sum(e => (e.EndedAt!.Value - e.StartedAt).TotalMinutes))
            .Distinct()
            .Order();
        var pendingTimesheets = await manager.GetPendingTimesheetsAsync();
        var pendingAbsences = await manager.GetPendingAbsencesAsync();
        var calendar = await employee.GetAbsenceCalendarAsync(today, today);
        var periods = await admin.GetSettlementPeriodsAsync(today.AddMonths(-2).Year);

        // Ten people and the administrator; starting the API again adds nothing.
        Assert.Equal(new { Teams = 4, Projects = 5, Employees = 11 }, counts);
        // Magdalena works 3/4 and Agnieszka 1/2 of full time.
        Assert.Equal(new[] { 240.0, 360.0 }, dailyMinutes);
        // Last week's timesheets of Jan and Magdalena wait for Piotr, and so do those of Ewa's
        // Michał and Agnieszka, since he stands in for her.
        Assert.Equal(
            new[] { "Agnieszka Szymańska", "Jan Wiśniewski", "Magdalena Wójcik", "Michał Dąbrowski" },
            pendingTimesheets.Select(t => t.Employee.Name).Order());
        Assert.All(pendingTimesheets, t => Assert.Equal(previousMonday, t.WeekStart));
        // Jan and Krzysztof ask Piotr; Michał asks Ewa, for whom Piotr stands in.
        Assert.Equal(
            new[] { "Jan Wiśniewski", "Krzysztof Woźniak", "Michał Dąbrowski" },
            pendingAbsences.Select(a => a.Employee.Name).Order());
        // Magdalena and Ewa are on leave today; a colleague does not see the type.
        var absentToday = calendar.Employees.Where(r => r.Absences.Any(a => a.Status == "Approved")).ToArray();
        Assert.Equal(new[] { "Ewa Lewandowska", "Magdalena Wójcik" }, absentToday.Select(r => r.Employee.Name).Order());
        Assert.All(absentToday.SelectMany(r => r.Absences), a => Assert.Null(a.Type));
        // The month before last is settled.
        Assert.NotNull(periods.Single(p => p.Month == today.AddMonths(-2).Month).ClosedAt);
    }

    private static async Task<HttpClient> SignInAsync(WebApplicationFactory<Program> app, string email)
    {
        var client = app.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }

    private static async Task<T> ExecuteDbContextAsync<T>(WebApplicationFactory<Program> app, Func<AppDbContext, Task<T>> action)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}

/// <summary>On a Saturday, a day off; the milestone's presentation is on one.</summary>
public sealed class DemoDataOnSaturdayTests(HrSystemApiFactory factory) : DemoDataTests(factory)
{
    protected override DateTimeOffset? StartAt(DateOnly today) =>
        BusinessTime.AtBusinessTime(Next(today, DayOfWeek.Saturday), new TimeOnly(9, 0));
}

/// <summary>Early on a Monday, before what was planned for that day would have happened.</summary>
public sealed class DemoDataEarlyOnMondayTests(HrSystemApiFactory factory) : DemoDataTests(factory)
{
    protected override DateTimeOffset? StartAt(DateOnly today) =>
        BusinessTime.AtBusinessTime(Next(today, DayOfWeek.Monday), new TimeOnly(6, 30));
}

/// <summary>On New Year's Day: this week's and other absences have to be split at the end of the year.</summary>
public sealed class DemoDataOnNewYearsDayTests(HrSystemApiFactory factory) : DemoDataTests(factory)
{
    protected override DateTimeOffset? StartAt(DateOnly today) =>
        BusinessTime.AtBusinessTime(new DateOnly(today.Year + 1, 1, 1), new TimeOnly(10, 0));
}
