using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Api.Tests;

/// <summary>
/// Deputies: a manager names a deputy who, for a period, decides on the requests of the manager's
/// direct reports. Every test works with a new manager, an employee reporting to them and a deputy
/// who is neither's manager. Assignments cannot start in the past, so active ones start today.
/// </summary>
public sealed class DeputiesTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    private DateOnly Today => factory.Clock.GetBusinessToday();

    private DateOnly NextFebruary => new(Today.Year + 1, 2, 8);

    [Fact]
    public async Task ActiveDeputy_DecidesOnTheManagersReports_AndHearsAboutTheirRequests()
    {
        var team = await ArrangeAsync();

        var response = await team.Manager.AssignDeputyAsync(team.DeputyId, Today, Today.AddDays(7));
        var assignment = await response.ReadAsAsync<DeputyAssignment>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(("Active", team.ManagerId, team.DeputyId, true), (assignment.Status, assignment.Principal.Id, assignment.Deputy.Id, assignment.CanRevoke));
        var assigned = Assert.Single((await team.Deputy.GetNotificationsAsync()).Items);
        Assert.Equal(("DeputyAssigned", team.ManagerId, assignment.Id), (assigned.Type, assigned.Actor.Id, assigned.DeputyAssignment!.Id));

        var managerView = await team.Manager.GetMyDeputiesAsync();
        var deputyView = await team.Deputy.GetMyDeputiesAsync();
        Assert.True(managerView.CanAssign);
        Assert.Equal([assignment.Id], managerView.AsPrincipal.Select(a => a.Id));
        Assert.Equal((false, assignment.Id, false), (deputyView.CanAssign, Assert.Single(deputyView.AsDeputy).Id, deputyView.AsDeputy[0].CanRevoke));
        Assert.True((await team.Deputy.GetFromJsonAsync<ApprovalSummary>("/api/approvals/summary"))!.IsApprover);

        // New requests go to the manager and the deputy; either decides.
        var absence = await team.Employee.CreateAbsenceAsync("AnnualLeave", NextFebruary, NextFebruary.AddDays(4));
        var timesheet = await (await team.Employee.SubmitTimesheetAsync(LastMonday)).ReadAsAsync<Timesheet>();

        Assert.Equal(2, (await team.Manager.GetNotificationsAsync()).Items.Length);
        Assert.Equal(
            ["TimesheetSubmitted", "AbsenceRequested", "DeputyAssigned"],
            (await team.Deputy.GetNotificationsAsync()).Items.Select(n => n.Type));
        Assert.Contains(await team.Deputy.GetPendingAbsencesAsync(), r => r.Id == absence.Id);
        Assert.Contains(await team.Deputy.GetPendingTimesheetsAsync(), t => t.Id == timesheet.Id);

        var approvedAbsence = await (await team.Deputy.ApproveAbsenceAsync(absence.Id)).ReadAsAsync<AbsenceRequest>();
        var approvedTimesheet = await (await team.Deputy.ApproveTimesheetAsync(timesheet.Id!.Value)).ReadAsAsync<TimesheetDetail>();

        Assert.Equal(("Approved", team.DeputyId), (approvedAbsence.Status, approvedAbsence.DecidedBy!.Id));
        Assert.Equal(team.DeputyId, approvedTimesheet.Timesheet.DecidedBy!.Id);
    }

    [Fact]
    public async Task UpcomingAndRevokedAssignments_GiveNoRights()
    {
        var team = await ArrangeAsync();
        var upcoming = await (await team.Manager.AssignDeputyAsync(team.DeputyId, Today.AddDays(1), Today.AddDays(5))).ReadAsAsync<DeputyAssignment>();
        var absence = await team.Employee.CreateAbsenceAsync("SickLeave", NextFebruary, NextFebruary.AddDays(1));

        Assert.Equal("Upcoming", upcoming.Status);
        Assert.False((await team.Deputy.GetFromJsonAsync<ApprovalSummary>("/api/approvals/summary"))!.IsApprover);
        Assert.DoesNotContain((await team.Deputy.GetNotificationsAsync()).Items, n => n.Type == "AbsenceRequested");
        Assert.Equal(HttpStatusCode.NotFound, (await team.Deputy.ApproveAbsenceAsync(absence.Id)).StatusCode);

        // Revoking ends an active assignment at once.
        var revokedUpcoming = await (await team.Manager.RevokeDeputyAsync(upcoming.Id)).ReadAsAsync<DeputyAssignment>();
        var active = await (await team.Manager.AssignDeputyAsync(team.DeputyId, Today, Today)).ReadAsAsync<DeputyAssignment>();
        var whileActive = await team.Deputy.GetPendingAbsencesAsync();
        var revoked = await (await team.Manager.RevokeDeputyAsync(active.Id)).ReadAsAsync<DeputyAssignment>();
        var again = await team.Manager.RevokeDeputyAsync(active.Id);

        Assert.Equal(("Revoked", team.ManagerId, false), (revokedUpcoming.Status, revokedUpcoming.RevokedBy!.Id, revokedUpcoming.CanRevoke));
        Assert.Contains(whileActive, r => r.Id == absence.Id);
        Assert.Equal("Revoked", revoked.Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
        Assert.Empty(await team.Deputy.GetPendingAbsencesAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await team.Deputy.ApproveAbsenceAsync(absence.Id)).StatusCode);
        Assert.Equal(2, (await team.Deputy.GetNotificationsAsync()).Items.Count(n => n.Type == "DeputyRevoked"));
        Assert.Empty((await team.Manager.GetMyDeputiesAsync()).AsPrincipal);
    }

    [Fact]
    public async Task Assign_ValidatesThePeriodAndTheDeputy()
    {
        var team = await ArrangeAsync();
        var leaving = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var leavingId = (await leaving.GetCurrentUserAsync()).EmployeeId;
        await factory.ExecuteDbContextAsync(db => db.Employees
            .Where(e => e.Id == leavingId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.EmploymentEndDate, Today.AddDays(3))));

        var inThePast = await team.Manager.AssignDeputyAsync(team.DeputyId, Today.AddDays(-1), Today.AddDays(3));
        var endsBeforeStart = await team.Manager.AssignDeputyAsync(team.DeputyId, Today.AddDays(5), Today.AddDays(4));
        var self = await team.Manager.AssignDeputyAsync(team.ManagerId, Today, Today.AddDays(3));
        var unknown = await team.Manager.AssignDeputyAsync(Guid.NewGuid(), Today, Today.AddDays(3));
        var leavesBeforeTheEnd = await team.Manager.AssignDeputyAsync(leavingId, Today, Today.AddDays(7));
        var withoutDeputy = await team.Manager.PostAsJsonAsync("/api/deputies", new { startDate = Today, endDate = Today });

        Assert.All(
            [inThePast, endsBeforeStart, self, unknown, leavesBeforeTheEnd],
            response => Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode));
        Assert.Equal(HttpStatusCode.BadRequest, withoutDeputy.StatusCode);

        // One deputy at a time; the next one may start the day after.
        var first = await team.Manager.AssignDeputyAsync(team.DeputyId, Today.AddDays(10), Today.AddDays(14));
        var overlapping = await team.Manager.AssignDeputyAsync(team.EmployeeId, Today.AddDays(14), Today.AddDays(20));
        var next = await team.Manager.AssignDeputyAsync(team.EmployeeId, Today.AddDays(15), Today.AddDays(20));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
        Assert.Equal(HttpStatusCode.Created, next.StatusCode);
    }

    [Fact]
    public async Task OnlyThePrincipalOrHr_AssignAndRevoke()
    {
        var team = await ArrangeAsync();
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var outsider = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));

        var forSomeoneElse = await team.Employee.AssignDeputyAsync(team.DeputyId, Today, Today, principalId: team.ManagerId);
        var byHr = await (await hr.AssignDeputyAsync(team.DeputyId, Today.AddDays(1), Today.AddDays(2), principalId: team.ManagerId))
            .ReadAsAsync<DeputyAssignment>();

        Assert.Equal(HttpStatusCode.Forbidden, forSomeoneElse.StatusCode);
        Assert.Equal(team.ManagerId, byHr.Principal.Id);
        // HR acted for the manager, so the manager hears about it too.
        Assert.Contains((await team.Manager.GetNotificationsAsync()).Items, n => n.Type == "DeputyAssigned" && n.DeputyAssignment!.Id == byHr.Id);
        Assert.Contains((await team.Deputy.GetNotificationsAsync()).Items, n => n.Type == "DeputyAssigned" && n.DeputyAssignment!.Id == byHr.Id);

        Assert.Equal(HttpStatusCode.Forbidden, (await team.Deputy.RevokeDeputyAsync(byHr.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.RevokeDeputyAsync(byHr.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/deputies/{byHr.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync("/api/hr/deputies")).StatusCode);

        var revoked = await (await team.Manager.RevokeDeputyAsync(byHr.Id)).ReadAsAsync<DeputyAssignment>();
        var current = await hr.GetFromJsonAsync<DeputyAssignment[]>("/api/hr/deputies");
        var all = await hr.GetFromJsonAsync<DeputyAssignment[]>("/api/hr/deputies?includePast=true");

        Assert.Equal("Revoked", revoked.Status);
        Assert.DoesNotContain(current!, a => a.Id == byHr.Id);
        Assert.Equal(("Revoked", team.ManagerId), all!.Where(a => a.Id == byHr.Id).Select(a => (a.Status, a.RevokedBy!.Id)).Single());
    }

    [Fact]
    public async Task Deputy_DoesNotDecideOnTheirOwnRequests()
    {
        var team = await ArrangeAsync();
        await factory.SetManagerAsync(team.DeputyId, team.ManagerId);
        (await team.Manager.AssignDeputyAsync(team.DeputyId, Today, Today.AddDays(3))).EnsureSuccessStatusCode();

        var own = await team.Deputy.CreateAbsenceAsync("AnnualLeave", NextFebruary, NextFebruary.AddDays(2));

        Assert.Equal(HttpStatusCode.Forbidden, (await team.Deputy.ApproveAbsenceAsync(own.Id)).StatusCode);
        Assert.DoesNotContain(await team.Deputy.GetPendingAbsencesAsync(), r => r.Id == own.Id);
        Assert.DoesNotContain((await team.Deputy.GetNotificationsAsync()).Items, n => n.Type == "AbsenceRequested");
        Assert.Contains((await team.Manager.GetNotificationsAsync()).Items, n => n.AbsenceRequest?.Id == own.Id);
    }

    private DateOnly LastMonday => BusinessTime.StartOfWeek(Today).AddDays(-7);

    private sealed record TeamSetup(
        HttpClient Manager, Guid ManagerId, HttpClient Employee, Guid EmployeeId, HttpClient Deputy, Guid DeputyId);

    /// <summary>A new manager with a new direct report, and a new employee to be the deputy; all signed in.</summary>
    private async Task<TeamSetup> ArrangeAsync()
    {
        var manager = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Manager));
        var employee = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var deputy = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var managerId = (await manager.GetCurrentUserAsync()).EmployeeId;
        var employeeId = (await employee.GetCurrentUserAsync()).EmployeeId;
        var deputyId = (await deputy.GetCurrentUserAsync()).EmployeeId;
        await factory.SetManagerAsync(employeeId, managerId);

        return new TeamSetup(manager, managerId, employee, employeeId, deputy, deputyId);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
