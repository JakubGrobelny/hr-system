using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Domain.Absences;
using HrSystem.Domain.SettlementPeriods;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

// Inside the namespace, so they take precedence over the API response records with the same names.
using AbsenceRequest = HrSystem.Domain.Absences.AbsenceRequest;
using Employee = HrSystem.Domain.Employees.Employee;
using LeaveAdjustment = HrSystem.Domain.Absences.LeaveAdjustment;

/// <summary>
/// Rules of absences enforced by PostgreSQL: an employee's active absences do not overlap, requests
/// follow their workflow and keep their period, closed settlement periods lock them, and HR's leave
/// corrections are append-only. A closed month stays closed and the tests share the class's
/// database, so each test has its own months of 2023.
/// </summary>
public sealed class AbsenceDatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task OverlappingActiveAbsences_AreRejected_ButCancelledOnesFreeTheirDays()
    {
        var people = await AddPeopleAsync();
        var first = new AbsenceRequest(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 3, 6), Day(2023, 3, 10), 5, null);
        await AddAsync(first);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ExclusionViolation, () =>
            AddAsync(new AbsenceRequest(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 3, 10), Day(2023, 3, 14), 3, null)));
        await ExecuteSqlAsync($"UPDATE absence_requests SET status = 'cancelled', cancelled_at = now() WHERE id = {first.Id}");
        await AddAsync(new AbsenceRequest(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 3, 10), Day(2023, 3, 14), 3, null));

        Assert.Equal("ex_absence_requests_no_overlap", error.ConstraintName);
    }

    [Fact]
    public async Task Request_WithAnInvalidPeriodOrDecision_IsRejected()
    {
        var people = await AddPeopleAsync();
        var request = new AbsenceRequest(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 4, 3), Day(2023, 4, 7), 5, null);
        await AddAsync(request);

        var acrossYears = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => InsertPendingAsync(
            people.EmployeeId, Day(2023, 12, 29), Day(2024, 1, 2), workingDays: 2));
        var tooManyDays = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => InsertPendingAsync(
            people.EmployeeId, Day(2023, 4, 17), Day(2023, 4, 18), workingDays: 3));
        var approvedByNobody = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE absence_requests SET status = 'approved' WHERE id = {request.Id}"));
        var approvedByThemselves = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE absence_requests SET status = 'approved', decided_at = now(), decided_by_id = employee_id WHERE id = {request.Id}"));

        Assert.Equal("ck_absence_requests_period", acrossYears.ConstraintName);
        Assert.Equal("ck_absence_requests_working_days", tooManyDays.ConstraintName);
        Assert.Equal("ck_absence_requests_decision", approvedByNobody.ConstraintName);
        Assert.Equal("ck_absence_requests_not_own_decision", approvedByThemselves.ConstraintName);
    }

    [Fact]
    public async Task Request_FollowsTheWorkflow_AndKeepsItsPeriod()
    {
        var people = await AddPeopleAsync();
        var rejected = new AbsenceRequest(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 6, 5), Day(2023, 6, 9), 5, null);
        await AddAsync(rejected);
        await UpdateAsync(rejected.Id, r => r.Reject(people.ManagerId, "Termin wdrożenia.", DateTimeOffset.UtcNow));

        var createdApproved = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO absence_requests (id, employee_id, type, start_date, end_date, working_days, status, decided_at, decided_by_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.EmployeeId}, 'annual_leave', {Day(2023, 6, 19)}, {Day(2023, 6, 19)}, 1,
                     'approved', now(), {people.ManagerId}, now())
             """));
        var approvedAfterRejection = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE absence_requests SET status = 'approved', decision_comment = NULL WHERE id = {rejected.Id}"));
        var moved = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE absence_requests SET end_date = end_date + 3, working_days = 6 WHERE id = {rejected.Id}"));

        Assert.Equal("ck_absence_requests_status_transition", createdApproved.ConstraintName);
        Assert.Equal("ck_absence_requests_status_transition", approvedAfterRejection.ConstraintName);
        Assert.Equal("ck_absence_requests_fixed", moved.ConstraintName);
    }

    [Fact]
    public async Task AbsencesOfAClosedPeriod_CannotBeAddedChangedOrDeleted()
    {
        var people = await AddPeopleAsync();
        var approved = new AbsenceRequest(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 5, 8), Day(2023, 5, 12), 5, null);
        await AddAsync(approved);
        await UpdateAsync(approved.Id, r => r.Approve(people.ManagerId, DateTimeOffset.UtcNow));
        await AddAsync(new ClosedPeriod(2023, 5, people.ManagerId, DateTimeOffset.UtcNow));

        var added = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new AbsenceRequest(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 5, 15), Day(2023, 5, 16), 2, null)));
        // Only its first days lie in May.
        var overlapping = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new AbsenceRequest(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 5, 31), Day(2023, 6, 2), 3, null)));
        var cancelled = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE absence_requests SET status = 'cancelled', cancelled_at = now() WHERE id = {approved.Id}"));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"DELETE FROM absence_requests WHERE id = {approved.Id}"));

        Assert.All([added, overlapping, cancelled, deleted], error => Assert.Equal("ck_absence_requests_period_closed", error.ConstraintName));

        // June stays open.
        await AddAsync(new AbsenceRequest(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 6, 1), Day(2023, 6, 2), 2, null));
    }

    [Fact]
    public async Task Closing_WhileAnAbsenceRequestOfThePeriodWaitsForDecision_IsRejected()
    {
        var people = await AddPeopleAsync();
        // From 30 August to 1 September 2023: both months.
        await AddAsync(new AbsenceRequest(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 8, 30), Day(2023, 9, 1), 3, null));

        var august = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new ClosedPeriod(2023, 8, people.ManagerId, DateTimeOffset.UtcNow)));
        var september = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(new ClosedPeriod(2023, 9, people.ManagerId, DateTimeOffset.UtcNow)));

        Assert.All([august, september], error => Assert.Equal("ck_closed_periods_no_pending_absence", error.ConstraintName));
    }

    [Fact]
    public async Task LeaveCorrections_CannotBeChangedOrDeleted()
    {
        var people = await AddPeopleAsync();
        var adjustment = new LeaveAdjustment(people.EmployeeId, 2023, 3, "Urlop zaległy", people.ManagerId, DateTimeOffset.UtcNow);
        await AddAsync(adjustment);

        var changed = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE leave_adjustments SET days = 30 WHERE id = {adjustment.Id}"));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"DELETE FROM leave_adjustments WHERE id = {adjustment.Id}"));
        var truncated = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"TRUNCATE leave_adjustments"));
        var zero = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO leave_adjustments (id, employee_id, year, days, reason, created_by_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.EmployeeId}, 2023, 0, 'Nic', {people.ManagerId}, now())
             """));

        Assert.All([changed, deleted, truncated], error => Assert.Equal("ck_leave_adjustments_append_only", error.ConstraintName));
        Assert.Equal("ck_leave_adjustments_days", zero.ConstraintName);
    }

    [Fact]
    public async Task AbsenceNotification_MustReferenceItsRequest()
    {
        var people = await AddPeopleAsync();
        var request = new AbsenceRequest(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 10, 2), Day(2023, 10, 3), 2, null);
        await AddAsync(request);

        var withoutRequest = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO notifications (id, recipient_id, type, actor_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.ManagerId}, 'absence_requested', {people.EmployeeId}, now())
             """));
        var timesheetTypeWithRequest = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO notifications (id, recipient_id, type, actor_id, absence_request_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.ManagerId}, 'timesheet_submitted', {people.EmployeeId}, {request.Id}, now())
             """));
        await ExecuteSqlAsync(
            $"""
             INSERT INTO notifications (id, recipient_id, type, actor_id, absence_request_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.ManagerId}, 'absence_requested', {people.EmployeeId}, {request.Id}, now())
             """);

        Assert.All([withoutRequest, timesheetTypeWithRequest], error => Assert.Equal("ck_notifications_subject", error.ConstraintName));
    }

    [Fact]
    public async Task Employee_WithNegativePriorSeniority_IsRejected()
    {
        var people = await AddPeopleAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE employees SET prior_seniority_months = -1 WHERE id = {people.EmployeeId}"));

        Assert.Equal("ck_employees_prior_seniority", error.ConstraintName);
    }

    private static DateOnly Day(int year, int month, int day) => new(year, month, day);

    private sealed record People(Guid EmployeeId, Guid ManagerId);

    /// <summary>A new employee and their manager, hired in 2020.</summary>
    private async Task<People> AddPeopleAsync()
    {
        var manager = new Employee("Test", "Kierownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2020, 1, 1));
        await AddAsync(manager);
        var employee = new Employee("Test", "Pracownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2020, 1, 1));
        employee.ReportTo(manager.Id);
        await AddAsync(employee);

        return new People(employee.Id, manager.Id);
    }

    private Task InsertPendingAsync(Guid employeeId, DateOnly startDate, DateOnly endDate, int workingDays) =>
        ExecuteSqlAsync(
            $"""
             INSERT INTO absence_requests (id, employee_id, type, start_date, end_date, working_days, status, created_at)
             VALUES ({Guid.CreateVersion7()}, {employeeId}, 'annual_leave', {startDate}, {endDate}, {workingDays}, 'pending', now())
             """);

    private Task UpdateAsync(Guid requestId, Action<AbsenceRequest> change) =>
        factory.ExecuteDbContextAsync(async db =>
        {
            change(await db.AbsenceRequests.SingleAsync(r => r.Id == requestId));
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
