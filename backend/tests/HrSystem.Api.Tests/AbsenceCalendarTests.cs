using System.Net;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Api.Tests;

/// <summary>
/// The absence calendar. Every test works with a new team of new users: an employee and a colleague
/// who both report to a manager from the same team. Absences are requested for next year, in
/// September, which has no public holidays.
/// </summary>
public sealed class AbsenceCalendarTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    private int NextYear => factory.Clock.GetBusinessToday().Year + 1;

    [Fact]
    public async Task Calendar_ShowsApprovedAndPendingAbsences_AndTheirTypesOnlyToThoseWhoMaySeeThem()
    {
        var team = await ArrangeAsync();
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var outsider = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var outsiderId = (await outsider.GetCurrentUserAsync()).EmployeeId;
        var (from, to) = (new DateOnly(NextYear, 9, 1), new DateOnly(NextYear, 9, 30));
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 9, 7));

        // Leave from August into September is shown whole; rejected, withdrawn and later absences are not.
        var approved = await team.Employee.CreateAbsenceAsync("AnnualLeave", new DateOnly(NextYear, 8, 27), from.AddDays(1));
        (await team.Manager.ApproveAbsenceAsync(approved.Id)).EnsureSuccessStatusCode();
        var pending = await team.Employee.CreateAbsenceAsync("SickLeave", monday, monday.AddDays(1));
        var rejected = await team.Employee.CreateAbsenceAsync("UnpaidLeave", monday.AddDays(14), monday.AddDays(15));
        (await team.Manager.RejectAbsenceAsync(rejected.Id, "Termin wdrożenia.")).EnsureSuccessStatusCode();
        var withdrawn = await team.Employee.CreateAbsenceAsync("OccasionalLeave", monday.AddDays(16), monday.AddDays(16));
        (await team.Employee.CancelAbsenceAsync(withdrawn.Id)).EnsureSuccessStatusCode();
        await team.Employee.CreateAbsenceAsync("AnnualLeave", new DateOnly(NextYear, 10, 12), new DateOnly(NextYear, 10, 13));
        var colleagues = await team.Colleague.CreateAbsenceAsync("ChildCareLeave", monday.AddDays(2), monday.AddDays(2));
        await outsider.CreateAbsenceAsync("AnnualLeave", monday, monday.AddDays(4));

        var asColleague = await team.Colleague.GetAbsenceCalendarAsync(from, to, team.TeamId);
        var asManager = await team.Manager.GetAbsenceCalendarAsync(from, to, team.TeamId);
        var asHr = await hr.GetAbsenceCalendarAsync(from, to, team.TeamId);
        var asEmployee = await team.Employee.GetAbsenceCalendarAsync(from, to, team.TeamId);
        var company = await team.Colleague.GetAbsenceCalendarAsync(from, to);

        Assert.Equal((from, to), (asColleague.From, asColleague.To));
        Assert.Equal(
            new[] { team.EmployeeId, team.ColleagueId, team.ManagerId }.Order(),
            asColleague.Employees.Select(r => r.Employee.Id).Order());
        Assert.All(asColleague.Employees, row => Assert.Equal(team.TeamId, row.Team!.Id));

        // A colleague sees when the employee is away, but not why.
        var seenByColleague = Row(asColleague, team.EmployeeId);
        Assert.Equal((false, false), (seenByColleague.CanSeeDetails, seenByColleague.CanReview));
        AbsenceCalendarEntry[] withoutTypes =
        [
            new(approved.Id, new DateOnly(NextYear, 8, 27), from.AddDays(1), null, "Approved"),
            new(pending.Id, monday, monday.AddDays(1), null, "Pending"),
        ];
        Assert.Equal(withoutTypes, seenByColleague.Absences);
        var own = Row(asColleague, team.ColleagueId);
        Assert.Equal((true, "ChildCareLeave", colleagues.Id), (own.CanSeeDetails, Assert.Single(own.Absences).Type, own.Absences[0].Id));
        Assert.Empty(Row(asColleague, team.ManagerId).Absences);

        // The manager decides on the employee's requests, HR sees everyone's, and the employee their own.
        var seenByManager = Row(asManager, team.EmployeeId);
        Assert.Equal((true, true), (seenByManager.CanSeeDetails, seenByManager.CanReview));
        Assert.Equal(["AnnualLeave", "SickLeave"], seenByManager.Absences.Select(a => a.Type));
        var seenByHr = Row(asHr, team.EmployeeId);
        Assert.Equal((true, false), (seenByHr.CanSeeDetails, seenByHr.CanReview));
        Assert.Equal(["AnnualLeave", "SickLeave"], seenByHr.Absences.Select(a => a.Type));
        var seenByEmployee = Row(asEmployee, team.EmployeeId);
        Assert.Equal((true, false, 2), (seenByEmployee.CanSeeDetails, seenByEmployee.CanReview, seenByEmployee.Absences.Length));
        Assert.Null(Assert.Single(Row(asEmployee, team.ColleagueId).Absences).Type);

        // Without a team: the whole company.
        Assert.Null(Row(company, outsiderId).Team);
        Assert.Null(Assert.Single(Row(company, outsiderId).Absences).Type);
        Assert.Equal(2, Row(company, team.EmployeeId).Absences.Length);
    }

    [Fact]
    public async Task Calendar_ListsOnlyThoseEmployedOnADayOfTheRange()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await hr.CreateTeamAsync();
        var newcomer = await hr.CreateEmployeeAsync(teamId: team.Id, hireDate: new DateOnly(NextYear, 3, 1));
        var leaver = await hr.CreateEmployeeAsync(teamId: team.Id, hireDate: new DateOnly(2024, 4, 1));
        await factory.ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == leaver.Id);
            employee.SetEmploymentPeriod(employee.HireDate, new DateOnly(2025, 6, 30));
            await db.SaveChangesAsync();
        });

        async Task<Guid[]> EmployeesAsync(DateOnly from, DateOnly to) =>
            (await hr.GetAbsenceCalendarAsync(from, to, team.Id)).Employees.Select(r => r.Employee.Id).ToArray();

        Assert.Empty(await EmployeesAsync(new DateOnly(NextYear, 2, 1), new DateOnly(NextYear, 2, 28)));
        Assert.Equal([newcomer.Id], await EmployeesAsync(new DateOnly(NextYear, 2, 15), new DateOnly(NextYear, 3, 1)));
        Assert.Equal([leaver.Id], await EmployeesAsync(new DateOnly(2025, 6, 30), new DateOnly(2025, 7, 31)));
        Assert.Empty(await EmployeesAsync(new DateOnly(2025, 7, 1), new DateOnly(2025, 7, 31)));
    }

    [Fact]
    public async Task Calendar_TakesARangeOfAtMostAYear()
    {
        var client = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var start = new DateOnly(NextYear, 1, 1);

        var withoutEnd = await client.GetAsync($"/api/absences/calendar?from={start:yyyy-MM-dd}");
        var endsBeforeStart = await client.GetAbsenceCalendarResponseAsync(start, start.AddDays(-1));
        var tooLong = await client.GetAbsenceCalendarResponseAsync(start, start.AddDays(366));
        var tooEarly = await client.GetAbsenceCalendarResponseAsync(new DateOnly(1989, 12, 1), new DateOnly(1989, 12, 31));
        var unknownTeam = await client.GetAbsenceCalendarAsync(start, start.AddDays(365), Guid.NewGuid());

        Assert.All(
            [withoutEnd, endsBeforeStart, tooLong, tooEarly],
            response => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode));
        Assert.Empty(unknownTeam.Employees);
    }

    private static AbsenceCalendarRow Row(AbsenceCalendar calendar, Guid employeeId) =>
        Assert.Single(calendar.Employees, r => r.Employee.Id == employeeId);

    private static DateOnly MondayOnOrAfter(DateOnly day) =>
        day.AddDays(((int)DayOfWeek.Monday - (int)day.DayOfWeek + 7) % 7);

    private sealed record TeamSetup(
        Guid TeamId, HttpClient Employee, Guid EmployeeId, HttpClient Colleague, Guid ColleagueId, HttpClient Manager, Guid ManagerId);

    /// <summary>A new team: an employee and a colleague reporting to a manager, all signed in.</summary>
    private async Task<TeamSetup> ArrangeAsync()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await hr.CreateTeamAsync();
        var manager = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Manager));
        var employee = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var colleague = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var managerId = (await manager.GetCurrentUserAsync()).EmployeeId;
        var employeeId = (await employee.GetCurrentUserAsync()).EmployeeId;
        var colleagueId = (await colleague.GetCurrentUserAsync()).EmployeeId;

        await factory.SetManagerAsync(employeeId, managerId);
        await factory.SetManagerAsync(colleagueId, managerId);
        await factory.ExecuteDbContextAsync(async db =>
        {
            Guid[] members = [managerId, employeeId, colleagueId];
            foreach (var member in await db.Employees.Where(e => members.Contains(e.Id)).ToListAsync())
            {
                member.AssignTo(team.Id, positionId: null);
            }

            await db.SaveChangesAsync();
        });

        return new TeamSetup(team.Id, employee, employeeId, colleague, colleagueId, manager, managerId);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
