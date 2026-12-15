using System.Linq.Expressions;
using HrSystem.Application.Abstractions;
using HrSystem.Application.Approvals;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Application.Notifications;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Common;
using HrSystem.Domain.Notifications;
using HrSystem.LaborLaw;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Absences;

/// <summary>
/// Absence requests: the employee asks for days off, an approver (see <see cref="Approvers"/>)
/// approves or rejects them, and the employee can withdraw a request until the absence starts. Both
/// sides are notified. Annual leave is checked against what is left (see <see cref="LeaveBalances"/>).
/// </summary>
public sealed class AbsenceRequestService(
    IAppDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    Approvers approvers,
    LeaveBalances balances,
    NotificationService notifications)
{
    /// <summary>The signed-in employee's requests starting in <paramref name="year"/>, latest first.</summary>
    public async Task<IReadOnlyList<AbsenceRequestDto>> GetMineAsync(int year, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        LeaveBalances.EnsureSupported(year);
        var (yearStart, yearEnd) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

        return await FindAsync(
            r => r.EmployeeId == me && r.StartDate >= yearStart && r.StartDate <= yearEnd, isApprover: false, cancellationToken);
    }

    /// <summary>The signed-in employee's annual leave in <paramref name="year"/>.</summary>
    public Task<LeaveBalanceDto> GetMyBalanceAsync(int year, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        LeaveBalances.EnsureSupported(year);
        return balances.GetAsync(me, year, timeProvider.GetBusinessToday(), cancellationToken);
    }

    /// <summary>
    /// A request, visible to its employee and to those who decide on the employee's requests; for
    /// anyone else it does not exist.
    /// </summary>
    public async Task<AbsenceRequestDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var employeeId = await db.AbsenceRequests.Where(r => r.Id == id).Select(r => (Guid?)r.EmployeeId).FirstOrDefaultAsync(cancellationToken)
                         ?? throw new NotFoundException(nameof(AbsenceRequest), id);

        var isApprover = await approvers.CurrentUserApprovesAsync(employeeId, cancellationToken);
        if (employeeId != me && !isApprover)
        {
            throw new NotFoundException(nameof(AbsenceRequest), id);
        }

        return (await FindAsync(r => r.Id == id, isApprover, cancellationToken)).Single();
    }

    /// <summary>Submits a request of the signed-in employee and notifies their approvers.</summary>
    public async Task<AbsenceRequestDto> CreateAsync(CreateAbsenceRequest request, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var (type, startDate, endDate) = (request.Type!.Value, request.StartDate!.Value, request.EndDate!.Value);
        var today = timeProvider.GetBusinessToday();

        LeaveBalances.EnsureSupported(startDate.Year);
        LeaveBalances.EnsureSupported(endDate.Year);
        if (type == AbsenceType.OnDemandLeave && startDate < today)
        {
            throw new DomainException("Leave on demand is requested at the latest on its first day.");
        }

        // An invalid period is rejected by the constructor before its working days would matter. The
        // absence takes the employee's current working time on each of its working days.
        var isValidPeriod = startDate <= endDate && startDate.Year == endDate.Year;
        var workingTime = await balances.GetWorkingTimeAsync(me, cancellationToken);
        var absence = new AbsenceRequest(
            me,
            type,
            startDate,
            endDate,
            isValidPeriod ? Leave.WorkingDays(startDate, endDate) : 0,
            isValidPeriod ? Leave.Minutes(startDate, endDate, workingTime) : 0,
            request.Comment);

        var employment = await db.Employees
            .Where(e => e.Id == me)
            .Select(e => new { e.HireDate, e.EmploymentEndDate })
            .SingleAsync(cancellationToken);
        if (startDate < employment.HireDate || endDate > employment.EmploymentEndDate)
        {
            throw new DomainException("The absence has to lie within your employment.");
        }

        // Also enforced by the trigger trg_absence_requests_check; this gives a clear message.
        var closed = await db.ClosedPeriods
            .Where(p => p.StartDate <= endDate && p.EndDate >= startDate)
            .OrderBy(p => p.StartDate)
            .Select(p => (DateOnly?)p.StartDate)
            .FirstOrDefaultAsync(cancellationToken);
        if (closed is { } month)
        {
            throw new DomainException($"The settlement period {month:yyyy-MM} is closed, so absences cannot be added to it.");
        }

        var approverIds = await approvers.GetApproverIdsAsync(me, cancellationToken);
        if (approverIds.Count == 0)
        {
            throw new DomainException(
                "Nobody can approve your request: you have no manager and there is no other HR employee. Ask HR to assign your manager.");
        }

        // The check of the leave left and the new request are one step: concurrent requests of the
        // year wait for each other (the database also rejects overlapping absences on its own).
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await balances.LockAsync(me, startDate.Year, cancellationToken);

        if (await db.AbsenceRequests.AnyAsync(
                r => r.EmployeeId == me
                     && (r.Status == AbsenceRequestStatus.Pending || r.Status == AbsenceRequestStatus.Approved)
                     && r.StartDate <= endDate
                     && r.EndDate >= startDate,
                cancellationToken))
        {
            throw new ConflictException("You already have an absence in this period.");
        }

        await balances.EnsureAvailableAsync(absence, cancellationToken);

        db.AbsenceRequests.Add(absence);
        notifications.NotifyAboutAbsenceRequest(approverIds, NotificationType.AbsenceRequested, me, absence.Id);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetByIdAsync(absence.Id, cancellationToken);
    }

    /// <summary>
    /// Withdraws the signed-in employee's request: a pending one at any time, an approved one before it
    /// starts. The approvers are told when an approved absence is cancelled.
    /// </summary>
    public async Task<AbsenceRequestDto> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var absence = await db.AbsenceRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                      ?? throw new NotFoundException(nameof(AbsenceRequest), id);

        if (absence.EmployeeId != me)
        {
            throw await approvers.CurrentUserApprovesAsync(absence.EmployeeId, cancellationToken)
                ? new ForbiddenAccessException("Only the employee can cancel their request.")
                : new NotFoundException(nameof(AbsenceRequest), id);
        }

        var wasApproved = absence.Status == AbsenceRequestStatus.Approved;
        absence.Cancel(timeProvider.GetBusinessToday(), timeProvider.GetUtcNow());
        if (wasApproved)
        {
            var approverIds = await approvers.GetApproverIdsAsync(me, cancellationToken);
            notifications.NotifyAboutAbsenceRequest(approverIds, NotificationType.AbsenceCancelled, me, absence.Id);
        }

        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>Requests waiting for the signed-in user's decision, oldest first.</summary>
    public async Task<IReadOnlyList<PendingAbsenceRequestDto>> GetPendingAsync(CancellationToken cancellationToken)
    {
        var employeeIds = approvers.EmployeesApprovedByCurrentUser();
        var pending = await db.AbsenceRequests
            .AsNoTracking()
            .Where(r => r.Status == AbsenceRequestStatus.Pending && employeeIds.Contains(r.EmployeeId))
            .OrderBy(r => r.CreatedAt)
            .Select(r => new
            {
                r.Id,
                Employee = new EntityRef(r.Employee!.Id, r.Employee.FirstName + " " + r.Employee.LastName),
                r.Type,
                r.StartDate,
                r.EndDate,
                r.WorkingDays,
                r.WorkingMinutes,
                r.Comment,
                r.CreatedAt,
                r.Employee.WorkingTimeNumerator,
                r.Employee.WorkingTimeDenominator,
            })
            .ToListAsync(cancellationToken);

        // The leave left of each employee and year the annual leave requests are in.
        var today = timeProvider.GetBusinessToday();
        var remaining = new Dictionary<(Guid, int), int>();
        foreach (var key in pending
                     .Where(r => AbsenceRequest.UsesAnnualLeave(r.Type))
                     .Select(r => (r.Employee.Id, r.StartDate.Year))
                     .Distinct())
        {
            remaining[key] = (await balances.GetAsync(key.Id, key.Year, today, cancellationToken)).RemainingMinutes;
        }

        return pending
            .Select(r => new PendingAbsenceRequestDto(
                r.Id,
                r.Employee,
                r.Type,
                r.StartDate,
                r.EndDate,
                r.WorkingDays,
                r.WorkingMinutes,
                r.Comment,
                r.CreatedAt,
                new WorkingTimeFraction(r.WorkingTimeNumerator, r.WorkingTimeDenominator).DailyMinutes,
                remaining.TryGetValue((r.Employee.Id, r.StartDate.Year), out var minutes) ? minutes : null))
            .ToList();
    }

    public Task<AbsenceRequestDto> ApproveAsync(Guid id, CancellationToken cancellationToken) =>
        DecideAsync(id, NotificationType.AbsenceApproved, (absence, me, now) => absence.Approve(me, now), cancellationToken);

    public Task<AbsenceRequestDto> RejectAsync(Guid id, RejectAbsenceRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, NotificationType.AbsenceRejected, (absence, me, now) => absence.Reject(me, request.Comment, now), cancellationToken);

    private async Task<AbsenceRequestDto> DecideAsync(
        Guid id, NotificationType outcome, Action<AbsenceRequest, Guid, DateTimeOffset> decide, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var absence = await db.AbsenceRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                      ?? throw new NotFoundException(nameof(AbsenceRequest), id);

        if (!await approvers.CurrentUserApprovesAsync(absence.EmployeeId, cancellationToken))
        {
            // The employee can see their own request, so they learn why they cannot decide on it; to
            // anyone else it does not exist.
            throw absence.EmployeeId == me
                ? new ForbiddenAccessException("Employees cannot decide on their own requests.")
                : new NotFoundException(nameof(AbsenceRequest), id);
        }

        decide(absence, me, timeProvider.GetUtcNow());
        notifications.NotifyAboutAbsenceRequest([absence.EmployeeId], outcome, me, absence.Id);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    private async Task<List<AbsenceRequestDto>> FindAsync(
        Expression<Func<AbsenceRequest, bool>> predicate, bool isApprover, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var today = timeProvider.GetBusinessToday();

        var requests = await db.AbsenceRequests
            .AsNoTracking()
            .Where(predicate)
            .OrderByDescending(r => r.StartDate)
            .Select(r => new
            {
                r.Id,
                Employee = new EntityRef(r.Employee!.Id, r.Employee.FirstName + " " + r.Employee.LastName),
                r.Type,
                r.StartDate,
                r.EndDate,
                r.WorkingDays,
                r.WorkingMinutes,
                r.Comment,
                r.Status,
                r.CreatedAt,
                r.DecidedAt,
                DecidedBy = r.DecidedBy == null ? null : new EntityRef(r.DecidedBy.Id, r.DecidedBy.FirstName + " " + r.DecidedBy.LastName),
                r.DecisionComment,
                r.CancelledAt,
            })
            .ToListAsync(cancellationToken);

        return requests
            .Select(r => new AbsenceRequestDto(
                r.Id,
                r.Employee,
                r.Type,
                r.StartDate,
                r.EndDate,
                r.WorkingDays,
                r.WorkingMinutes,
                r.Comment,
                r.Status,
                r.CreatedAt,
                r.DecidedAt,
                r.DecidedBy,
                r.DecisionComment,
                r.CancelledAt,
                CanCancel: r.Employee.Id == me
                           && (r.Status == AbsenceRequestStatus.Pending || (r.Status == AbsenceRequestStatus.Approved && r.StartDate > today)),
                CanDecide: isApprover && r.Employee.Id != me && r.Status == AbsenceRequestStatus.Pending))
            .ToList();
    }

    private Guid CurrentEmployeeId() =>
        currentUser.EmployeeId ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
}
