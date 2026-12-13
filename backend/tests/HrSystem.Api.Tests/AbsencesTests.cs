using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Security;

namespace HrSystem.Api.Tests;

/// <summary>
/// Absence requests, the annual leave they use, HR's corrections and the notifications. Every test
/// works with a new employee (hired on 1 January 2024, so entitled to 20 days a year) and a new
/// manager, so other tests' requests never show up. Requests are made for next year, whose leave
/// is untouched, in weeks without public holidays (February, September, October).
/// </summary>
public sealed class AbsencesTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    private int NextYear => factory.Clock.GetBusinessToday().Year + 1;

    [Fact]
    public async Task Create_TakesTheWorkingDaysAndNotifiesTheManager()
    {
        var team = await ArrangeAsync();
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 2, 8));

        var absence = await team.Employee.CreateAbsenceAsync("AnnualLeave", monday, monday.AddDays(6), "Ferie");

        Assert.Equal(("Pending", 5, "Ferie"), (absence.Status, absence.WorkingDays, absence.Comment));
        Assert.Equal((true, false), (absence.CanCancel, absence.CanDecide));
        var balance = await team.Employee.GetLeaveBalanceAsync(NextYear);
        Assert.Equal((20, 20, "Full"), (balance.AnnualDays, balance.EntitledDays, balance.Basis));
        Assert.Equal((0, 5, 15), (balance.UsedDays, balance.PendingDays, balance.RemainingDays));

        var notification = Assert.Single((await team.Manager.GetNotificationsAsync()).Items);
        Assert.Equal(("AbsenceRequested", team.EmployeeId), (notification.Type, notification.Actor.Id));
        Assert.Equal((absence.Id, "AnnualLeave", monday), (notification.AbsenceRequest!.Id, notification.AbsenceRequest.Type, notification.AbsenceRequest.StartDate));
        var pending = Assert.Single(await team.Manager.GetPendingAbsencesAsync());
        Assert.Equal((absence.Id, team.EmployeeId, 15), (pending.Id, pending.Employee.Id, pending.RemainingDays));
        Assert.Equal(
            new ApprovalSummary(IsApprover: true, PendingTimesheets: 0, PendingAbsenceRequests: 1),
            await team.Manager.GetFromJsonAsync<ApprovalSummary>("/api/approvals/summary"));
    }

    [Fact]
    public async Task Approve_NotifiesTheEmployeeAndCountsTheDaysAsUsed()
    {
        var team = await ArrangeAsync();
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 9, 8));
        var absence = await team.Employee.CreateAbsenceAsync("AnnualLeave", monday, monday.AddDays(4));

        var detail = await team.Manager.GetFromJsonAsync<AbsenceRequest>($"/api/absences/{absence.Id}");
        var approved = await (await team.Manager.ApproveAbsenceAsync(absence.Id)).ReadAsAsync<AbsenceRequest>();
        var again = await team.Manager.ApproveAbsenceAsync(absence.Id);

        Assert.True(detail!.CanDecide);
        Assert.Equal(("Approved", team.ManagerId, false), (approved.Status, approved.DecidedBy!.Id, approved.CanDecide));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
        Assert.Empty(await team.Manager.GetPendingAbsencesAsync());

        var notification = Assert.Single((await team.Employee.GetNotificationsAsync()).Items);
        Assert.Equal(("AbsenceApproved", team.ManagerId), (notification.Type, notification.Actor.Id));
        var balance = await team.Employee.GetLeaveBalanceAsync(NextYear);
        Assert.Equal((5, 0, 15), (balance.UsedDays, balance.PendingDays, balance.RemainingDays));
        Assert.Equal([absence.Id], (await team.Employee.GetFromJsonAsync<AbsenceRequest[]>($"/api/absences?year={NextYear}"))!.Select(a => a.Id));
    }

    [Fact]
    public async Task Reject_RequiresAReasonAndFreesTheDays()
    {
        var team = await ArrangeAsync();
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 10, 6));
        var absence = await team.Employee.CreateAbsenceAsync("AnnualLeave", monday, monday.AddDays(4));

        var withoutReason = await team.Manager.RejectAbsenceAsync(absence.Id, " ");
        var rejected = await (await team.Manager.RejectAbsenceAsync(absence.Id, "Termin wdrożenia.")).ReadAsAsync<AbsenceRequest>();
        var balance = await team.Employee.GetLeaveBalanceAsync(NextYear);
        var askedAgain = await team.Employee.RequestAbsenceAsync("AnnualLeave", monday, monday.AddDays(4));

        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
        Assert.Equal(("Rejected", "Termin wdrożenia.", false), (rejected.Status, rejected.DecisionComment, rejected.CanCancel));
        Assert.Equal("AbsenceRejected", Assert.Single((await team.Employee.GetNotificationsAsync()).Items).Type);
        Assert.Equal(20, balance.RemainingDays);
        Assert.Equal(HttpStatusCode.Created, askedAgain.StatusCode);
    }

    [Fact]
    public async Task Create_RejectsOverlapsAndInvalidPeriods()
    {
        var team = await ArrangeAsync();
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 2, 8));
        await team.Employee.CreateAbsenceAsync("AnnualLeave", monday, monday.AddDays(4));

        var overlapping = await team.Employee.RequestAbsenceAsync("SickLeave", monday.AddDays(4), monday.AddDays(8));
        var weekendOnly = await team.Employee.RequestAbsenceAsync("AnnualLeave", monday.AddDays(5), monday.AddDays(6));
        var endsBeforeStart = await team.Employee.RequestAbsenceAsync("AnnualLeave", monday.AddDays(14), monday.AddDays(13));
        var acrossYears = await team.Employee.RequestAbsenceAsync("UnpaidLeave", new DateOnly(NextYear, 12, 28), new DateOnly(NextYear + 1, 1, 4));
        var beforeHire = await team.Employee.RequestAbsenceAsync("AnnualLeave", new DateOnly(2023, 6, 5), new DateOnly(2023, 6, 6));
        var unknownType = await team.Employee.RequestAbsenceAsync("Sabbatical", monday.AddDays(21), monday.AddDays(22));

        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
        Assert.All(
            [weekendOnly, endsBeforeStart, acrossYears, beforeHire],
            response => Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode));
        Assert.Equal(HttpStatusCode.BadRequest, unknownType.StatusCode);
    }

    [Fact]
    public async Task Create_RefusesMoreAnnualLeaveThanIsLeft_UntilHrCorrectsIt()
    {
        var team = await ArrangeAsync();
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        // July has no public holidays, and more than 20 working days.
        var (julyStart, julyEnd) = (new DateOnly(NextYear, 7, 1), new DateOnly(NextYear, 7, 31));

        var tooMuch = await team.Employee.RequestAbsenceAsync("AnnualLeave", julyStart, julyEnd);
        var corrected = await (await hr.AddLeaveAdjustmentAsync(team.EmployeeId, NextYear, 5, "Urlop zaległy")).ReadAsAsync<EmployeeLeave>();
        var july = await team.Employee.CreateAbsenceAsync("AnnualLeave", julyStart, julyEnd);
        var balance = await team.Employee.GetLeaveBalanceAsync(NextYear);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMuch.StatusCode);
        Assert.Contains("Not enough annual leave", (await tooMuch.Content.ReadFromJsonAsync<Problem>())!.Detail);
        Assert.Equal((5, 25), (corrected.Balance.AdjustmentDays, corrected.Balance.RemainingDays));
        Assert.Equal(25 - july.WorkingDays, balance.RemainingDays);
    }

    [Fact]
    public async Task OnDemandLeave_StartsTodayAtTheEarliest_AndIsLimitedTo4DaysAYear()
    {
        var team = await ArrangeAsync();
        var today = factory.Clock.GetBusinessToday();
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 9, 8));

        var past = await team.Employee.RequestAbsenceAsync("OnDemandLeave", today.AddDays(-1), today.AddDays(-1));
        var fiveDays = await team.Employee.RequestAbsenceAsync("OnDemandLeave", monday, monday.AddDays(4));
        var fourDays = await team.Employee.RequestAbsenceAsync("OnDemandLeave", monday, monday.AddDays(3));
        var fifthDay = await team.Employee.RequestAbsenceAsync("OnDemandLeave", monday.AddDays(7), monday.AddDays(7));
        var balance = await team.Employee.GetLeaveBalanceAsync(NextYear);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, past.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fiveDays.StatusCode);
        Assert.Equal(HttpStatusCode.Created, fourDays.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fifthDay.StatusCode);
        // Leave on demand is a part of the annual leave.
        Assert.Equal((4, 4, 4, 16), (balance.OnDemandDays, balance.OnDemandLimit, balance.PendingDays, balance.RemainingDays));
    }

    [Fact]
    public async Task ChildCareLeave_IsLimitedTo2DaysAYear_AndDoesNotUseAnnualLeave()
    {
        var team = await ArrangeAsync();
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 10, 6));

        var threeDays = await team.Employee.RequestAbsenceAsync("ChildCareLeave", monday, monday.AddDays(2));
        var twoDays = await team.Employee.RequestAbsenceAsync("ChildCareLeave", monday, monday.AddDays(1));
        var balance = await team.Employee.GetLeaveBalanceAsync(NextYear);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, threeDays.StatusCode);
        Assert.Equal(HttpStatusCode.Created, twoDays.StatusCode);
        Assert.Equal((2, 2, 0, 20), (balance.ChildCareDays, balance.ChildCareLimit, balance.PendingDays, balance.RemainingDays));
    }

    [Fact]
    public async Task Cancel_FreesTheDays_AndTellsTheManagerAboutAnApprovedAbsence()
    {
        var team = await ArrangeAsync();
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 2, 8));
        var pending = await team.Employee.CreateAbsenceAsync("AnnualLeave", monday, monday.AddDays(4));
        var approved = await team.Employee.CreateAbsenceAsync("AnnualLeave", monday.AddDays(7), monday.AddDays(11));
        (await team.Manager.ApproveAbsenceAsync(approved.Id)).EnsureSuccessStatusCode();

        var byManager = await team.Manager.CancelAbsenceAsync(pending.Id);
        var cancelled = await (await team.Employee.CancelAbsenceAsync(pending.Id)).ReadAsAsync<AbsenceRequest>();
        var again = await team.Employee.CancelAbsenceAsync(pending.Id);
        var cancelledApproved = await (await team.Employee.CancelAbsenceAsync(approved.Id)).ReadAsAsync<AbsenceRequest>();

        Assert.Equal(HttpStatusCode.Forbidden, byManager.StatusCode);
        Assert.Equal(("Cancelled", false), (cancelled.Status, cancelled.CanCancel));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
        Assert.Equal(("Cancelled", team.ManagerId), (cancelledApproved.Status, cancelledApproved.DecidedBy!.Id));
        Assert.Equal(20, (await team.Employee.GetLeaveBalanceAsync(NextYear)).RemainingDays);

        // Withdrawing a request the manager has not decided on yet is not worth a notification.
        var cancellation = Assert.Single((await team.Manager.GetNotificationsAsync()).Items, n => n.Type == "AbsenceCancelled");
        Assert.Equal(approved.Id, cancellation.AbsenceRequest!.Id);
    }

    [Fact]
    public async Task ApprovedAbsence_CannotBeCancelledOnceItHasStarted()
    {
        var team = await ArrangeAsync();
        var monday = BusinessTime.StartOfWeek(factory.Clock.GetBusinessToday()).AddDays(-14);
        var absence = await team.Employee.CreateAbsenceAsync("AnnualLeave", monday, monday.AddDays(4));
        (await team.Manager.ApproveAbsenceAsync(absence.Id)).EnsureSuccessStatusCode();

        var stored = await team.Employee.GetFromJsonAsync<AbsenceRequest>($"/api/absences/{absence.Id}");
        var response = await team.Employee.CancelAbsenceAsync(absence.Id);

        Assert.False(stored!.CanCancel);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task OtherManagers_NeitherSeeNorDecide_AndEmployeesCannotApproveTheirOwn()
    {
        var team = await ArrangeAsync();
        var otherManager = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Manager));
        var monday = MondayOnOrAfter(new DateOnly(NextYear, 9, 8));
        var absence = await team.Employee.CreateAbsenceAsync("SickLeave", monday, monday.AddDays(2));

        var detail = await otherManager.GetAsync($"/api/absences/{absence.Id}");
        var approve = await otherManager.ApproveAbsenceAsync(absence.Id);
        var own = await team.Employee.ApproveAbsenceAsync(absence.Id);

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, approve.StatusCode);
        Assert.Empty(await otherManager.GetPendingAbsencesAsync());
        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
    }

    [Fact]
    public async Task Balance_FollowsTheEmploymentAndSeniority()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var joined = await hr.CreateEmployeeAsync(hireDate: new DateOnly(2024, 3, 15));
        var senior = await hr.CreateEmployeeAsync(hireDate: new DateOnly(2024, 3, 15), priorSeniorityMonths: 120);
        var firstJob = await hr.CreateEmployeeAsync(hireDate: new DateOnly(2024, 3, 15), isFirstJob: true);

        var joinedLeave = (await hr.GetEmployeeLeaveAsync(joined.Id, 2024)).Balance;
        var seniorLeave = (await hr.GetEmployeeLeaveAsync(senior.Id, 2025)).Balance;
        var firstJobLeave = (await hr.GetEmployeeLeaveAsync(firstJob.Id, 2024)).Balance;
        var beforeHire = (await hr.GetEmployeeLeaveAsync(joined.Id, 2023)).Balance;

        // March to December: 10/12 of 20 days, rounded up.
        Assert.Equal(("Prorated", 10, 17), (joinedLeave.Basis, joinedLeave.Months, joinedLeave.EntitledDays));
        Assert.Equal((120, "Full", 26, 26), (senior.PriorSeniorityMonths, seniorLeave.Basis, seniorLeave.AnnualDays, seniorLeave.EntitledDays));
        // Nine months of work end by 14 December 2024.
        Assert.Equal((true, "Accruing", 9, 15), (firstJob.IsFirstJob, firstJobLeave.Basis, firstJobLeave.Months, firstJobLeave.EntitledDays));
        Assert.Equal(new DateOnly(2024, 12, 31), firstJobLeave.AsOf);
        Assert.Equal(("NotEmployed", 0), (beforeHire.Basis, beforeHire.EntitledDays));
    }

    [Fact]
    public async Task HrCorrections_ChangeTheBalance_AndAreForHrOnly()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var hrId = (await hr.GetCurrentUserAsync()).EmployeeId;
        var employee = await hr.CreateEmployeeAsync(hireDate: new DateOnly(2024, 1, 1));
        var colleague = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var added = await (await hr.AddLeaveAdjustmentAsync(employee.Id, 2025, 4, "Urlop zaległy z 2024 r.")).ReadAsAsync<EmployeeLeave>();
        var zero = await hr.AddLeaveAdjustmentAsync(employee.Id, 2025, 0, "Nic");
        var withoutReason = await hr.AddLeaveAdjustmentAsync(employee.Id, 2025, 1, null);
        var unknownEmployee = await hr.AddLeaveAdjustmentAsync(Guid.NewGuid(), 2025, 1, "Powód");
        var asEmployee = await colleague.AddLeaveAdjustmentAsync(employee.Id, 2025, 1, "Powód");
        var readAsEmployee = await colleague.GetAsync($"/api/hr/employees/{employee.Id}/leave/2025");

        var adjustment = Assert.Single(added.Adjustments);
        Assert.Equal((4, "Urlop zaległy z 2024 r.", hrId), (adjustment.Days, adjustment.Reason, adjustment.CreatedBy.Id));
        Assert.Equal((4, 24), (added.Balance.AdjustmentDays, added.Balance.RemainingDays));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, zero.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asEmployee.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readAsEmployee.StatusCode);
    }

    [Fact]
    public async Task ClosingAMonth_WaitsForItsAbsenceRequests_AndLocksThem()
    {
        var team = await ArrangeAsync();
        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);
        var absence = await team.Employee.CreateAbsenceAsync("SickLeave", new DateOnly(2024, 2, 5), new DateOnly(2024, 2, 9));

        var whilePending = await admin.CloseSettlementPeriodAsync(2024, 2);
        var february = (await admin.GetSettlementPeriodsAsync(2024))[1];
        (await team.Manager.ApproveAbsenceAsync(absence.Id)).EnsureSuccessStatusCode();
        var afterDecision = await admin.CloseSettlementPeriodAsync(2024, 2);
        var added = await team.Employee.RequestAbsenceAsync("AnnualLeave", new DateOnly(2024, 2, 19), new DateOnly(2024, 2, 20));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, whilePending.StatusCode);
        Assert.Equal((1, false), (february.PendingAbsenceRequests, february.CanClose));
        Assert.Equal(HttpStatusCode.OK, afterDecision.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, added.StatusCode);
        Assert.Contains("closed", (await added.Content.ReadFromJsonAsync<Problem>())!.Detail);
    }

    private static DateOnly MondayOnOrAfter(DateOnly day) =>
        day.AddDays(((int)DayOfWeek.Monday - (int)day.DayOfWeek + 7) % 7);

    private sealed record TeamSetup(HttpClient Employee, Guid EmployeeId, HttpClient Manager, Guid ManagerId);

    /// <summary>A new employee reporting to a new manager, both signed in.</summary>
    private async Task<TeamSetup> ArrangeAsync()
    {
        var manager = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Manager));
        var employee = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var managerId = (await manager.GetCurrentUserAsync()).EmployeeId;
        var employeeId = (await employee.GetCurrentUserAsync()).EmployeeId;
        await factory.SetManagerAsync(employeeId, managerId);

        return new TeamSetup(employee, employeeId, manager, managerId);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
