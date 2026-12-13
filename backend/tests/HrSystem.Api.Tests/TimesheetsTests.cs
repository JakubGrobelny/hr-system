using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;

namespace HrSystem.Api.Tests;

/// <summary>
/// Submitting, approving and rejecting weekly timesheets, and the notifications they cause. Every
/// test works with a new employee and a new manager, so other tests' timesheets never show up.
/// </summary>
public sealed class TimesheetsTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    /// <summary>Monday two weeks ago: a past week, which can be submitted.</summary>
    private DateOnly Week => BusinessTime.StartOfWeek(factory.Clock.GetBusinessToday()).AddDays(-14);

    [Fact]
    public async Task Submit_LocksTheWeekAndNotifiesTheManager()
    {
        var team = await ArrangeAsync();
        var entry = await team.Employee.CreateTimeEntryAsync(team.ProjectId, Week, new TimeOnly(9, 0), new TimeOnly(12, 30));

        var timesheet = await (await team.Employee.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>();

        Assert.Equal("Submitted", timesheet.Status);
        Assert.Equal(12_600, timesheet.TotalSeconds);
        var submitted = Assert.Single(timesheet.History);
        Assert.Equal(("Submitted", team.EmployeeId), (submitted.Status, submitted.ChangedBy.Id));

        var added = await team.Employee.PostTimeEntryAsync(team.ProjectId, Week.AddDays(1), new TimeOnly(9, 0), new TimeOnly(10, 0));
        var deleted = await team.Employee.DeleteAsync($"/api/time-tracking/entries/{entry.Id}");
        var stored = await team.Employee.GetFromJsonAsync<TimeEntry>($"/api/time-tracking/entries/{entry.Id}");
        var nextWeek = await team.Employee.PostTimeEntryAsync(team.ProjectId, Week.AddDays(7), new TimeOnly(9, 0), new TimeOnly(10, 0));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, added.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, deleted.StatusCode);
        Assert.False(stored!.IsEditable);
        Assert.Equal(HttpStatusCode.Created, nextWeek.StatusCode);

        var notifications = await team.Manager.GetNotificationsAsync();
        var notification = Assert.Single(notifications.Items);
        Assert.Equal("TimesheetSubmitted", notification.Type);
        Assert.Equal(team.EmployeeId, notification.Actor.Id);
        Assert.Equal((timesheet.Id!.Value, Week), (notification.Timesheet!.Id, notification.Timesheet.WeekStart));
        Assert.False(notification.IsRead);
        Assert.Equal(1, notifications.UnreadCount);
    }

    [Fact]
    public async Task GetWeek_NotSubmitted_HasNoStatus()
    {
        var team = await ArrangeAsync();
        await team.Employee.CreateTimeEntryAsync(team.ProjectId, Week, new TimeOnly(9, 0), new TimeOnly(10, 0));

        var timesheet = await team.Employee.GetTimesheetWeekAsync(Week);

        Assert.Null(timesheet.Id);
        Assert.Null(timesheet.Status);
        Assert.Equal(team.EmployeeId, timesheet.Employee.Id);
        Assert.Equal(3600, timesheet.TotalSeconds);
        Assert.Empty(timesheet.History);
    }

    [Fact]
    public async Task Submit_TwiceWhileWaiting_Returns422()
    {
        var team = await ArrangeAsync();
        await team.Employee.SubmitTimesheetAsync(Week);

        var response = await team.Employee.SubmitTimesheetAsync(Week);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Submit_AFutureWeekOrNotAMonday_Returns422()
    {
        var team = await ArrangeAsync();
        var nextWeek = BusinessTime.StartOfWeek(factory.Clock.GetBusinessToday()).AddDays(7);

        var future = await team.Employee.SubmitTimesheetAsync(nextWeek);
        var tuesday = await team.Employee.SubmitTimesheetAsync(Week.AddDays(1));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, future.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tuesday.StatusCode);
    }

    [Fact]
    public async Task Submit_WhileTheTimerRuns_Returns422()
    {
        var team = await ArrangeAsync();
        await team.Employee.StartTimerAsync(team.ProjectId);
        var currentWeek = BusinessTime.StartOfWeek(factory.Clock.GetBusinessToday());

        var response = await team.Employee.SubmitTimesheetAsync(currentWeek);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Approve_KeepsTheWeekLockedAndNotifiesTheEmployee()
    {
        var team = await ArrangeAsync();
        await team.Employee.CreateTimeEntryAsync(team.ProjectId, Week, new TimeOnly(9, 0), new TimeOnly(17, 0));
        var timesheet = await (await team.Employee.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>();
        var id = timesheet.Id!.Value;

        var pending = Assert.Single(await team.Manager.GetPendingTimesheetsAsync());
        var detail = await team.Manager.GetFromJsonAsync<TimesheetDetail>($"/api/timesheets/{id}");
        var approved = await (await team.Manager.ApproveTimesheetAsync(id)).ReadAsAsync<TimesheetDetail>();

        Assert.Equal((id, team.EmployeeId, Week, 8L * 3600), (pending.Id, pending.Employee.Id, pending.WeekStart, pending.TotalSeconds));
        Assert.True(detail!.CanDecide);
        Assert.Single(detail.Entries);
        Assert.Equal("Approved", approved.Timesheet.Status);
        Assert.Equal(team.ManagerId, approved.Timesheet.DecidedBy!.Id);
        Assert.False(approved.CanDecide);
        Assert.Empty(await team.Manager.GetPendingTimesheetsAsync());

        var notification = Assert.Single((await team.Employee.GetNotificationsAsync()).Items);
        Assert.Equal(("TimesheetApproved", team.ManagerId), (notification.Type, notification.Actor.Id));

        var added = await team.Employee.PostTimeEntryAsync(team.ProjectId, Week.AddDays(2), new TimeOnly(9, 0), new TimeOnly(10, 0));
        var resubmitted = await team.Employee.SubmitTimesheetAsync(Week);
        var approvedAgain = await team.Manager.ApproveTimesheetAsync(id);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, added.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resubmitted.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, approvedAgain.StatusCode);
    }

    [Fact]
    public async Task Reject_UnlocksTheWeekUntilItIsSubmittedAgain()
    {
        var team = await ArrangeAsync();
        var id = (await (await team.Employee.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>()).Id!.Value;

        var withoutComment = await team.Manager.RejectTimesheetAsync(id, comment: " ");
        var rejected = await (await team.Manager.RejectTimesheetAsync(id, "Brakuje wpisów z piątku.")).ReadAsAsync<TimesheetDetail>();

        Assert.Equal(HttpStatusCode.BadRequest, withoutComment.StatusCode);
        Assert.Equal(("Rejected", "Brakuje wpisów z piątku."), (rejected.Timesheet.Status, rejected.Timesheet.DecisionComment));
        var notification = Assert.Single((await team.Employee.GetNotificationsAsync()).Items);
        Assert.Equal("TimesheetRejected", notification.Type);

        var added = await team.Employee.PostTimeEntryAsync(team.ProjectId, Week.AddDays(4), new TimeOnly(9, 0), new TimeOnly(10, 0));
        var resubmitted = await (await team.Employee.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>();

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.Equal(("Submitted", null, null), (resubmitted.Status, resubmitted.DecisionComment, resubmitted.DecidedBy));
        Assert.Equal(
            [("Submitted", team.EmployeeId, null), ("Rejected", team.ManagerId, "Brakuje wpisów z piątku."), ("Submitted", team.EmployeeId, null)],
            resubmitted.History.Select(h => (h.Status, h.ChangedBy.Id, h.Comment)));
        Assert.Equal(2, (await team.Manager.GetNotificationsAsync()).Items.Count(n => n.Type == "TimesheetSubmitted"));
    }

    [Fact]
    public async Task OtherManagers_NeitherSeeNorDecide()
    {
        var team = await ArrangeAsync();
        var otherManager = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Manager));
        var id = (await (await team.Employee.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>()).Id!.Value;

        var detail = await otherManager.GetAsync($"/api/timesheets/{id}");
        var approve = await otherManager.ApproveTimesheetAsync(id);

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, approve.StatusCode);
        Assert.Empty(await otherManager.GetPendingTimesheetsAsync());
    }

    [Fact]
    public async Task Employee_SeesButCannotDecideOnTheirOwnTimesheet()
    {
        var team = await ArrangeAsync();
        var id = (await (await team.Employee.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>()).Id!.Value;

        var detail = await team.Employee.GetFromJsonAsync<TimesheetDetail>($"/api/timesheets/{id}");
        var approve = await team.Employee.ApproveTimesheetAsync(id);

        Assert.False(detail!.CanDecide);
        Assert.Equal(HttpStatusCode.Forbidden, approve.StatusCode);
    }

    [Fact]
    public async Task EmployeeWithoutManager_IsHandledByHr()
    {
        var hrEmail = await factory.CreateUserAsync(Roles.Employee, Roles.Hr);
        var hr = await SignInAsync(hrEmail);
        var hrId = (await hr.GetCurrentUserAsync()).EmployeeId;
        var employee = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var employeeId = (await employee.GetCurrentUserAsync()).EmployeeId;

        var timesheet = await (await employee.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>();

        var notification = Assert.Single((await hr.GetNotificationsAsync()).Items, n => n.Timesheet?.Id == timesheet.Id);
        Assert.Equal(employeeId, notification.Actor.Id);
        Assert.Contains(await hr.GetPendingTimesheetsAsync(), t => t.Id == timesheet.Id);
        var approved = await (await hr.ApproveTimesheetAsync(timesheet.Id!.Value)).ReadAsAsync<TimesheetDetail>();
        Assert.Equal(hrId, approved.Timesheet.DecidedBy!.Id);
    }

    [Fact]
    public async Task HrEmployee_CannotDecideOnTheirOwnTimesheet()
    {
        var hr = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Hr));

        var timesheet = await (await hr.SubmitTimesheetAsync(Week)).ReadAsAsync<Timesheet>();

        Assert.DoesNotContain(await hr.GetPendingTimesheetsAsync(), t => t.Id == timesheet.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await hr.ApproveTimesheetAsync(timesheet.Id!.Value)).StatusCode);
    }

    [Fact]
    public async Task ApprovalSummary_ReflectsTheOrganizationStructure()
    {
        var team = await ArrangeAsync();
        await team.Employee.SubmitTimesheetAsync(Week);
        var hr = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Hr));

        var manager = await team.Manager.GetFromJsonAsync<ApprovalSummary>("/api/approvals/summary");
        var employee = await team.Employee.GetFromJsonAsync<ApprovalSummary>("/api/approvals/summary");
        var hrSummary = await hr.GetFromJsonAsync<ApprovalSummary>("/api/approvals/summary");

        Assert.Equal(new ApprovalSummary(IsApprover: true, PendingTimesheets: 1, PendingAbsenceRequests: 0), manager);
        Assert.Equal(new ApprovalSummary(IsApprover: false, PendingTimesheets: 0, PendingAbsenceRequests: 0), employee);
        Assert.True(hrSummary!.IsApprover);
    }

    [Fact]
    public async Task Notifications_CanBeMarkedAsRead()
    {
        var team = await ArrangeAsync();
        await team.Employee.SubmitTimesheetAsync(Week);
        await team.Employee.SubmitTimesheetAsync(Week.AddDays(-7));
        var notifications = await team.Manager.GetNotificationsAsync();

        var foreign = await team.Employee.PostAsync($"/api/notifications/{notifications.Items[0].Id}/read", content: null);
        var marked = await team.Manager.PostAsync($"/api/notifications/{notifications.Items[0].Id}/read", content: null);
        var afterOne = await team.Manager.GetNotificationsAsync();
        await team.Manager.PostAsync("/api/notifications/read-all", content: null);
        var afterAll = await team.Manager.GetNotificationsAsync();

        Assert.Equal(2, notifications.UnreadCount);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, marked.StatusCode);
        Assert.Equal(1, afterOne.UnreadCount);
        Assert.True(afterOne.Items.Single(n => n.Id == notifications.Items[0].Id).IsRead);
        Assert.Equal(0, afterAll.UnreadCount);
        Assert.All(afterAll.Items, n => Assert.True(n.IsRead));
    }

    private sealed record TeamSetup(HttpClient Employee, Guid EmployeeId, HttpClient Manager, Guid ManagerId, Guid ProjectId);

    /// <summary>
    /// A new employee reporting to a new manager, both signed in. The employee is a member of a
    /// new active project owned by the manager.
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

        return new TeamSetup(employee, employeeId, manager, managerId, project.Id);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
