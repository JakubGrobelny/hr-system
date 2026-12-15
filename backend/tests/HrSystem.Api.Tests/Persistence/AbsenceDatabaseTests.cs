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
        var first = FullTime(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 3, 6), Day(2023, 3, 10), 5);
        await AddAsync(first);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ExclusionViolation, () =>
            AddAsync(FullTime(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 3, 10), Day(2023, 3, 14), 3)));
        await ExecuteSqlAsync($"UPDATE absence_requests SET status = 'cancelled', cancelled_at = now() WHERE id = {first.Id}");
        await AddAsync(FullTime(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 3, 10), Day(2023, 3, 14), 3));

        Assert.Equal("ex_absence_requests_no_overlap", error.ConstraintName);
    }

    [Fact]
    public async Task Request_WithAnInvalidPeriodOrDecision_IsRejected()
    {
        var people = await AddPeopleAsync();
        var request = FullTime(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 4, 3), Day(2023, 4, 7), 5);
        await AddAsync(request);

        var acrossYears = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => InsertPendingAsync(
            people.EmployeeId, Day(2023, 12, 29), Day(2024, 1, 2), workingDays: 2, workingMinutes: 960));
        var tooManyDays = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => InsertPendingAsync(
            people.EmployeeId, Day(2023, 4, 17), Day(2023, 4, 18), workingDays: 3, workingMinutes: 1440));
        var approvedByNobody = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE absence_requests SET status = 'approved' WHERE id = {request.Id}"));
        var approvedByThemselves = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE absence_requests SET status = 'approved', decided_at = now(), decided_by_id = employee_id WHERE id = {request.Id}"));

        Assert.Equal("ck_absence_requests_period", acrossYears.ConstraintName);
        Assert.Equal("ck_absence_requests_working_days", tooManyDays.ConstraintName);
        Assert.Equal("ck_absence_requests_decision", approvedByNobody.ConstraintName);
        Assert.Equal("ck_absence_requests_not_own_decision", approvedByThemselves.ConstraintName);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(2, 961)]
    [InlineData(2, 481)]
    public async Task Request_TakesTheSameWorkingTime_UpTo8Hours_OnEachDay(int workingDays, int workingMinutes)
    {
        var people = await AddPeopleAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => InsertPendingAsync(
            people.EmployeeId, Day(2023, 4, 24), Day(2023, 4, 25), workingDays, workingMinutes));
        // Half time: 4 hours on each of the two days.
        await InsertPendingAsync(people.EmployeeId, Day(2023, 4, 24), Day(2023, 4, 25), workingDays: 2, workingMinutes: 480);

        Assert.Equal("ck_absence_requests_working_minutes", error.ConstraintName);
    }

    [Fact]
    public async Task Request_FollowsTheWorkflow_AndKeepsItsPeriod()
    {
        var people = await AddPeopleAsync();
        var rejected = FullTime(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 6, 5), Day(2023, 6, 9), 5);
        await AddAsync(rejected);
        await UpdateAsync(rejected.Id, r => r.Reject(people.ManagerId, "Termin wdrożenia.", DateTimeOffset.UtcNow));

        var createdApproved = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO absence_requests (id, employee_id, type, start_date, end_date, working_days, working_minutes, status, decided_at, decided_by_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.EmployeeId}, 'annual_leave', {Day(2023, 6, 19)}, {Day(2023, 6, 19)}, 1, 480,
                     'approved', now(), {people.ManagerId}, now())
             """));
        var approvedAfterRejection = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE absence_requests SET status = 'approved', decision_comment = NULL WHERE id = {rejected.Id}"));
        var moved = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE absence_requests SET end_date = end_date + 3, working_days = 6, working_minutes = 2880 WHERE id = {rejected.Id}"));
        var shortened = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE absence_requests SET working_minutes = 1200 WHERE id = {rejected.Id}"));

        Assert.Equal("ck_absence_requests_status_transition", createdApproved.ConstraintName);
        Assert.Equal("ck_absence_requests_status_transition", approvedAfterRejection.ConstraintName);
        Assert.All([moved, shortened], error => Assert.Equal("ck_absence_requests_fixed", error.ConstraintName));
    }

    [Fact]
    public async Task AbsencesOfAClosedPeriod_CannotBeAddedChangedOrDeleted()
    {
        var people = await AddPeopleAsync();
        var approved = FullTime(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 5, 8), Day(2023, 5, 12), 5);
        await AddAsync(approved);
        await UpdateAsync(approved.Id, r => r.Approve(people.ManagerId, DateTimeOffset.UtcNow));
        await AddAsync(new ClosedPeriod(2023, 5, people.ManagerId, DateTimeOffset.UtcNow));

        var added = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(FullTime(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 5, 15), Day(2023, 5, 16), 2)));
        // Only its first days lie in May.
        var overlapping = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            AddAsync(FullTime(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 5, 31), Day(2023, 6, 2), 3)));
        var cancelled = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE absence_requests SET status = 'cancelled', cancelled_at = now() WHERE id = {approved.Id}"));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"DELETE FROM absence_requests WHERE id = {approved.Id}"));

        Assert.All([added, overlapping, cancelled, deleted], error => Assert.Equal("ck_absence_requests_period_closed", error.ConstraintName));

        // June stays open.
        await AddAsync(FullTime(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 6, 1), Day(2023, 6, 2), 2));
    }

    [Fact]
    public async Task Closing_WhileAnAbsenceRequestOfThePeriodWaitsForDecision_IsRejected()
    {
        var people = await AddPeopleAsync();
        // From 30 August to 1 September 2023: both months.
        await AddAsync(FullTime(people.EmployeeId, AbsenceType.AnnualLeave, Day(2023, 8, 30), Day(2023, 9, 1), 3));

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
        var adjustment = new LeaveAdjustment(people.EmployeeId, 2023, 3 * 480, "Urlop zaległy", people.ManagerId, DateTimeOffset.UtcNow);
        await AddAsync(adjustment);

        var changed = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"UPDATE leave_adjustments SET minutes = 30 WHERE id = {adjustment.Id}"));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"DELETE FROM leave_adjustments WHERE id = {adjustment.Id}"));
        var truncated = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"TRUNCATE leave_adjustments"));
        var zero = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => InsertAdjustmentAsync(people, 0));
        var tooLarge = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => InsertAdjustmentAsync(people, -48001));

        Assert.All([changed, deleted, truncated], error => Assert.Equal("ck_leave_adjustments_append_only", error.ConstraintName));
        Assert.All([zero, tooLarge], error => Assert.Equal("ck_leave_adjustments_minutes", error.ConstraintName));
    }

    [Fact]
    public async Task AbsenceNotification_MustReferenceItsRequest()
    {
        var people = await AddPeopleAsync();
        var request = FullTime(people.EmployeeId, AbsenceType.SickLeave, Day(2023, 10, 2), Day(2023, 10, 3), 2);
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

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 1)]
    [InlineData(1, 7)]
    [InlineData(1, 32)]
    public async Task Employee_WithAnUnsupportedWorkingTime_IsRejected(int numerator, int denominator)
    {
        var people = await AddPeopleAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE employees SET working_time_numerator = {numerator}, working_time_denominator = {denominator} WHERE id = {people.EmployeeId}"));
        await ExecuteSqlAsync($"UPDATE employees SET working_time_numerator = 3, working_time_denominator = 16 WHERE id = {people.EmployeeId}");

        Assert.Equal("ck_employees_working_time", error.ConstraintName);
    }

    private static DateOnly Day(int year, int month, int day) => new(year, month, day);

    /// <summary>A request of a full-time employee: 8 hours on each working day.</summary>
    private static AbsenceRequest FullTime(Guid employeeId, AbsenceType type, DateOnly startDate, DateOnly endDate, int workingDays) =>
        new(employeeId, type, startDate, endDate, workingDays, workingDays * 480, null);

    private Task InsertAdjustmentAsync(People people, int minutes) =>
        ExecuteSqlAsync(
            $"""
             INSERT INTO leave_adjustments (id, employee_id, year, minutes, reason, created_by_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.EmployeeId}, 2023, {minutes}, 'Korekta', {people.ManagerId}, now())
             """);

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

    private Task InsertPendingAsync(Guid employeeId, DateOnly startDate, DateOnly endDate, int workingDays, int workingMinutes) =>
        ExecuteSqlAsync(
            $"""
             INSERT INTO absence_requests (id, employee_id, type, start_date, end_date, working_days, working_minutes, status, created_at)
             VALUES ({Guid.CreateVersion7()}, {employeeId}, 'annual_leave', {startDate}, {endDate}, {workingDays}, {workingMinutes}, 'pending', now())
             """);

    private Task UpdateAsync(Guid requestId, Action<AbsenceRequest> change) =>
        factory.ExecuteDbContextAsync(async db =>
        {
            change(await db.AbsenceRequests.SingleAsync(r => r.Id == requestId));
            await db.SaveChangesAsync();
        });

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
