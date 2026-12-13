using System.Linq.Expressions;
using HrSystem.Application.Abstractions;
using HrSystem.Application.Approvals;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Application.Notifications;
using HrSystem.Domain.Common;
using HrSystem.Domain.Notifications;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.TimeTracking;

/// <summary>
/// Weekly timesheets: the employee submits a week, an approver (see <see cref="Approvers"/>)
/// approves or rejects it. Both sides are notified. Submitting locks the week's entries until the
/// timesheet is rejected; the database enforces the lock and the allowed status changes as well.
/// </summary>
public sealed class TimesheetService(
    IAppDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    Approvers approvers,
    NotificationService notifications)
{
    /// <summary>The signed-in employee's week starting on <paramref name="weekStart"/>, submitted or not.</summary>
    public async Task<TimesheetDto> GetWeekAsync(DateOnly weekStart, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        EnsureMonday(weekStart);

        return await FindAsync(t => t.EmployeeId == me && t.WeekStart == weekStart, cancellationToken)
               ?? new TimesheetDto(
                   Id: null,
                   await db.Employees.Where(e => e.Id == me).Select(e => new EntityRef(e.Id, e.FirstName + " " + e.LastName)).SingleAsync(cancellationToken),
                   weekStart,
                   Status: null,
                   SubmittedAt: null,
                   DecidedAt: null,
                   DecidedBy: null,
                   DecisionComment: null,
                   await TotalSecondsAsync(me, weekStart, cancellationToken),
                   History: []);
    }

    /// <summary>Submits the signed-in employee's week for approval, or submits a rejected one again.</summary>
    public async Task<TimesheetDto> SubmitAsync(DateOnly weekStart, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        EnsureMonday(weekStart);

        if (weekStart > BusinessTime.StartOfWeek(timeProvider.GetBusinessToday()))
        {
            throw new DomainException("Only the current or a past week can be submitted.");
        }

        // A week lying entirely in closed settlement periods is settled (also enforced by the trigger
        // trg_timesheets_workflow). A week that only starts or ends in one can still be submitted:
        // the entries of its closed days are locked anyway.
        var weekEnd = weekStart.AddDays(6);
        if (await db.ClosedPeriods.AnyAsync(p => p.StartDate <= weekStart && weekStart <= p.EndDate, cancellationToken)
            && await db.ClosedPeriods.AnyAsync(p => p.StartDate <= weekEnd && weekEnd <= p.EndDate, cancellationToken))
        {
            throw new DomainException("The settlement period of this week is closed.");
        }

        // A timer started in or before the week would still add time to it when stopped.
        if (await db.TimeEntries.AnyAsync(e => e.EmployeeId == me && e.EndedAt == null && e.WorkDate <= weekEnd, cancellationToken))
        {
            throw new DomainException("Stop the timer before submitting the timesheet.");
        }

        // Submitting locks the week, so a timesheet nobody can approve would stay locked for good.
        var approverIds = await approvers.GetApproverIdsAsync(me, cancellationToken);
        if (approverIds.Count == 0)
        {
            throw new DomainException(
                "Nobody can approve your timesheet: you have no manager and there is no other HR employee. Ask HR to assign your manager.");
        }

        var now = timeProvider.GetUtcNow();
        var timesheet = await db.Timesheets.FirstOrDefaultAsync(t => t.EmployeeId == me && t.WeekStart == weekStart, cancellationToken);
        if (timesheet is null)
        {
            timesheet = new Timesheet(me, weekStart, now);
            db.Timesheets.Add(timesheet);
        }
        else
        {
            timesheet.Resubmit(now);
        }

        notifications.NotifyAboutTimesheet(approverIds, NotificationType.TimesheetSubmitted, me, timesheet.Id);
        await db.SaveChangesAsync(cancellationToken);

        return (await FindAsync(t => t.Id == timesheet.Id, cancellationToken))!;
    }

    /// <summary>Submitted timesheets waiting for the signed-in user's decision, oldest first.</summary>
    public async Task<IReadOnlyList<TimesheetSummaryDto>> GetPendingAsync(CancellationToken cancellationToken)
    {
        var employeeIds = approvers.EmployeesApprovedByCurrentUser();

        return await db.Timesheets
            .AsNoTracking()
            .Where(t => t.Status == TimesheetStatus.Submitted && employeeIds.Contains(t.EmployeeId))
            .OrderBy(t => t.SubmittedAt)
            .Select(t => new TimesheetSummaryDto(
                t.Id,
                new EntityRef(t.Employee!.Id, t.Employee.FirstName + " " + t.Employee.LastName),
                t.WeekStart,
                t.Status,
                t.SubmittedAt,
                db.WeeklyWorkTimes
                    .Where(w => w.EmployeeId == t.EmployeeId && w.WeekStart == t.WeekStart)
                    .Select(w => w.TotalSeconds)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// A timesheet with its entries. Visible to its employee and to those who decide on the
    /// employee's timesheets; for anyone else it does not exist.
    /// </summary>
    public async Task<TimesheetDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var timesheet = await FindAsync(t => t.Id == id, cancellationToken)
                        ?? throw new NotFoundException(nameof(Timesheet), id);

        var employeeId = timesheet.Employee.Id;
        var isApprover = await approvers.CurrentUserApprovesAsync(employeeId, cancellationToken);
        if (employeeId != me && !isApprover)
        {
            throw new NotFoundException(nameof(Timesheet), id);
        }

        var (weekStart, weekEnd) = (timesheet.WeekStart, timesheet.WeekStart.AddDays(6));
        var entries = await db.TimeEntries
            .AsNoTracking()
            .Where(e => e.EmployeeId == employeeId && e.WorkDate >= weekStart && e.WorkDate <= weekEnd)
            .ToDtosAsync(db, cancellationToken);

        return new TimesheetDetailDto(timesheet, entries, CanDecide: isApprover && timesheet.Status == TimesheetStatus.Submitted);
    }

    public Task<TimesheetDetailDto> ApproveAsync(Guid id, CancellationToken cancellationToken) =>
        DecideAsync(id, NotificationType.TimesheetApproved, (timesheet, me, now) => timesheet.Approve(me, now), cancellationToken);

    public Task<TimesheetDetailDto> RejectAsync(Guid id, RejectTimesheetRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, NotificationType.TimesheetRejected, (timesheet, me, now) => timesheet.Reject(me, request.Comment, now), cancellationToken);

    private async Task<TimesheetDetailDto> DecideAsync(
        Guid id, NotificationType outcome, Action<Timesheet, Guid, DateTimeOffset> decide, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var timesheet = await db.Timesheets.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
                        ?? throw new NotFoundException(nameof(Timesheet), id);

        if (!await approvers.CurrentUserApprovesAsync(timesheet.EmployeeId, cancellationToken))
        {
            // The employee can see their own timesheet, so they learn why they cannot decide on it;
            // to anyone else it does not exist.
            throw timesheet.EmployeeId == me
                ? new ForbiddenAccessException("Employees cannot decide on their own timesheets.")
                : new NotFoundException(nameof(Timesheet), id);
        }

        decide(timesheet, me, timeProvider.GetUtcNow());
        notifications.NotifyAboutTimesheet([timesheet.EmployeeId], outcome, me, timesheet.Id);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    private async Task<TimesheetDto?> FindAsync(Expression<Func<Timesheet, bool>> predicate, CancellationToken cancellationToken)
    {
        var timesheet = await db.Timesheets
            .AsNoTracking()
            .Where(predicate)
            .Select(t => new
            {
                t.Id,
                Employee = new EntityRef(t.Employee!.Id, t.Employee.FirstName + " " + t.Employee.LastName),
                t.WeekStart,
                t.Status,
                t.SubmittedAt,
                t.DecidedAt,
                DecidedBy = t.DecidedBy == null ? null : new EntityRef(t.DecidedBy.Id, t.DecidedBy.FirstName + " " + t.DecidedBy.LastName),
                t.DecisionComment,
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (timesheet is null)
        {
            return null;
        }

        var history = await db.TimesheetHistory
            .AsNoTracking()
            .Where(h => h.TimesheetId == timesheet.Id)
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.Id)
            .Select(h => new TimesheetHistoryDto(
                h.Status,
                h.ChangedAt,
                new EntityRef(h.ChangedBy!.Id, h.ChangedBy.FirstName + " " + h.ChangedBy.LastName),
                h.Comment))
            .ToListAsync(cancellationToken);

        return new TimesheetDto(
            timesheet.Id,
            timesheet.Employee,
            timesheet.WeekStart,
            timesheet.Status,
            timesheet.SubmittedAt,
            timesheet.DecidedAt,
            timesheet.DecidedBy,
            timesheet.DecisionComment,
            await TotalSecondsAsync(timesheet.Employee.Id, timesheet.WeekStart, cancellationToken),
            history);
    }

    private Task<long> TotalSecondsAsync(Guid employeeId, DateOnly weekStart, CancellationToken cancellationToken) =>
        db.WeeklyWorkTimes
            .Where(w => w.EmployeeId == employeeId && w.WeekStart == weekStart)
            .Select(w => w.TotalSeconds)
            .FirstOrDefaultAsync(cancellationToken);

    private static void EnsureMonday(DateOnly weekStart)
    {
        if (weekStart.DayOfWeek != DayOfWeek.Monday)
        {
            throw new DomainException("A timesheet week starts on a Monday.");
        }
    }

    private Guid CurrentEmployeeId() =>
        currentUser.EmployeeId ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
}
