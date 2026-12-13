using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Common;
using HrSystem.Domain.Projects;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.TimeTracking;

/// <summary>
/// Rules shared by manual entries and the timer. They are checked here to give clear messages;
/// the database enforces them as well (triggers trg_time_entries_project_rules,
/// trg_time_entries_closed_period and trg_time_entries_timesheet_lock, exclusion constraint
/// ex_time_entries_no_overlap), which also covers concurrent changes.
/// </summary>
public sealed class TimeEntryRules(IAppDbContext db)
{
    /// <summary>New time can be registered only in an active project the employee is a member of.</summary>
    public async Task EnsureCanRegisterTimeAsync(Guid employeeId, Guid projectId, CancellationToken cancellationToken)
    {
        var project = await db.Projects
                          .Where(p => p.Id == projectId)
                          .Select(p => new { p.Status, IsMember = p.Members.Any(m => m.EmployeeId == employeeId) })
                          .FirstOrDefaultAsync(cancellationToken)
                      ?? throw new DomainException("The selected project does not exist.");

        if (project.Status != ProjectStatus.Active)
        {
            throw new DomainException("Time can be registered only in active projects.");
        }

        if (!project.IsMember)
        {
            throw new DomainException("You are not assigned to the selected project.");
        }
    }

    public async Task<bool> CanRegisterTimeAsync(Guid employeeId, Guid projectId, CancellationToken cancellationToken) =>
        await db.Projects.AnyAsync(
            p => p.Id == projectId && p.Status == ProjectStatus.Active && p.Members.Any(m => m.EmployeeId == employeeId),
            cancellationToken);

    /// <summary>Entries of an archived project are read-only, except a timer still running in it.</summary>
    public async Task EnsureEditableAsync(TimeEntry entry, CancellationToken cancellationToken)
    {
        var status = await db.Projects.Where(p => p.Id == entry.ProjectId).Select(p => p.Status).SingleAsync(cancellationToken);
        if (status == ProjectStatus.Archived && !entry.IsRunning)
        {
            throw new DomainException("Time entries of an archived project cannot be changed.");
        }
    }

    /// <summary>
    /// The employee's entries of the day can be added, changed or deleted: its settlement period is
    /// open, and its week's timesheet neither waits for approval nor has been approved.
    /// </summary>
    public async Task EnsureDayOpenAsync(Guid employeeId, DateOnly date, CancellationToken cancellationToken)
    {
        await EnsurePeriodOpenAsync(date, cancellationToken);
        await EnsureWeekNotLockedAsync(employeeId, date, cancellationToken);
    }

    /// <summary>Also enforced by the trigger trg_time_entries_closed_period.</summary>
    private async Task EnsurePeriodOpenAsync(DateOnly date, CancellationToken cancellationToken)
    {
        if (await db.ClosedPeriods.AnyAsync(p => p.StartDate <= date && date <= p.EndDate, cancellationToken))
        {
            throw new DomainException($"The settlement period {date:yyyy-MM} is closed, so its time entries cannot be changed.");
        }
    }

    /// <summary>Also enforced by the trigger trg_time_entries_timesheet_lock.</summary>
    private async Task EnsureWeekNotLockedAsync(Guid employeeId, DateOnly date, CancellationToken cancellationToken)
    {
        var weekStart = BusinessTime.StartOfWeek(date);
        var status = await db.Timesheets
            .Where(t => t.EmployeeId == employeeId && t.WeekStart == weekStart)
            .Select(t => (TimesheetStatus?)t.Status)
            .FirstOrDefaultAsync(cancellationToken);

        switch (status)
        {
            case TimesheetStatus.Submitted:
                throw new DomainException(
                    $"The timesheet of the week starting {weekStart:yyyy-MM-dd} waits for approval, so its entries cannot be changed.");
            case TimesheetStatus.Approved:
                throw new DomainException(
                    $"The timesheet of the week starting {weekStart:yyyy-MM-dd} has been approved, so its entries cannot be changed.");
        }
    }

    /// <summary>
    /// An employee's entries cannot overlap. A running timer (<paramref name="end"/> = null) lasts
    /// until it is stopped, so it overlaps everything after its start.
    /// </summary>
    public async Task EnsureNoOverlapAsync(
        Guid employeeId, DateTimeOffset start, DateTimeOffset? end, Guid? exceptId, CancellationToken cancellationToken)
    {
        var entries = db.TimeEntries.Where(e => e.EmployeeId == employeeId && e.Id != exceptId
                                                && (e.EndedAt == null || e.EndedAt > start));
        if (end is { } endValue)
        {
            entries = entries.Where(e => e.StartedAt < endValue);
        }

        var overlapping = await entries
            .OrderBy(e => e.StartedAt)
            .Select(e => new { e.StartedAt, e.EndedAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (overlapping is null)
        {
            return;
        }

        if (overlapping.EndedAt is not { } overlappingEnd)
        {
            throw new ConflictException("The entry overlaps the running timer.");
        }

        var (date, startTime) = BusinessTime.ToBusinessDateTime(overlapping.StartedAt);
        var endTime = BusinessTime.ToBusinessDateTime(overlappingEnd).Time;
        throw new ConflictException($"The entry overlaps another entry: {date:yyyy-MM-dd} {startTime:HH\\:mm}–{endTime:HH\\:mm}.");
    }
}
