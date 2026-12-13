using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.TimeTracking;

/// <summary>
/// The start/stop timer. A running timer is a time entry without an end; stopping it gives it
/// one. A timer that ran past midnight is split into one entry per business day.
/// </summary>
public sealed class TimerService(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider, TimeEntryRules rules)
{
    /// <summary>The signed-in employee's running timer, or null.</summary>
    public async Task<TimeEntryDto?> GetAsync(CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var timers = await db.TimeEntries
            .AsNoTracking()
            .Where(e => e.EmployeeId == employeeId && e.EndedAt == null)
            .ToDtosAsync(db, cancellationToken);

        return timers.SingleOrDefault();
    }

    /// <summary>Starts the timer. A timer that is already running is stopped first.</summary>
    public async Task<TimeEntryDto> StartAsync(TimerRequest request, CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var projectId = request.ProjectId!.Value;
        await rules.EnsureCanRegisterTimeAsync(employeeId, projectId, cancellationToken);

        var now = Now();
        await rules.EnsureWeekNotLockedAsync(employeeId, BusinessTime.ToBusinessDateTime(now).Date, cancellationToken);
        Guid timerId;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await StopRunningAsync(employeeId, now, cancellationToken);

            var timer = new TimeEntry(employeeId, projectId, request.Description, now, endedAt: null);
            await rules.EnsureNoOverlapAsync(employeeId, now, end: null, exceptId: null, cancellationToken);
            db.TimeEntries.Add(timer);
            await db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            timerId = timer.Id;
        }

        return (await GetAsync(cancellationToken)) ?? throw new NotFoundException(nameof(TimeEntry), timerId);
    }

    /// <summary>Changes the project or description of the running timer.</summary>
    public async Task<TimeEntryDto> UpdateAsync(TimerRequest request, CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var timer = await FindRunningAsync(employeeId, cancellationToken)
                    ?? throw new ConflictException("No timer is running.");

        var projectId = request.ProjectId!.Value;
        if (projectId != timer.ProjectId)
        {
            await rules.EnsureCanRegisterTimeAsync(employeeId, projectId, cancellationToken);
        }

        timer.Describe(projectId, request.Description);
        await db.SaveChangesAsync(cancellationToken);

        return (await GetAsync(cancellationToken))!;
    }

    /// <summary>Stops the timer and returns the entries it produced: one per business day.</summary>
    public async Task<IReadOnlyList<TimeEntryDto>> StopAsync(CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();

        List<Guid> savedIds;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            savedIds = await StopRunningAsync(employeeId, Now(), cancellationToken)
                       ?? throw new ConflictException("No timer is running.");
            await transaction.CommitAsync(cancellationToken);
        }

        return await db.TimeEntries
            .AsNoTracking()
            .Where(e => savedIds.Contains(e.Id))
            .ToDtosAsync(db, cancellationToken);
    }

    /// <summary>
    /// Stops the running timer at <paramref name="now"/>. Returns the ids of the saved entries
    /// (none if the timer ran for less than a second), or null if no timer was running.
    /// </summary>
    private async Task<List<Guid>?> StopRunningAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var timer = await FindRunningAsync(employeeId, cancellationToken);
        if (timer is null)
        {
            return null;
        }

        if (now <= timer.StartedAt)
        {
            db.TimeEntries.Remove(timer);
            await db.SaveChangesAsync(cancellationToken);
            return [];
        }

        var parts = BusinessTime.SplitByBusinessDay(timer.StartedAt, now);

        // The timer is saved as finished first: while it runs, it overlaps every later entry.
        timer.Stop(parts[0].End);
        await db.SaveChangesAsync(cancellationToken);
        List<Guid> savedIds = [timer.Id];

        // The rest are new entries. If the project has been closed or the employee removed from it
        // in the meantime, no new time can be registered there, so the timer ends at midnight.
        if (parts.Count > 1 && await rules.CanRegisterTimeAsync(employeeId, timer.ProjectId, cancellationToken))
        {
            foreach (var (start, end) in parts.Skip(1))
            {
                var entry = new TimeEntry(employeeId, timer.ProjectId, timer.Description, start, end);
                db.TimeEntries.Add(entry);
                savedIds.Add(entry.Id);
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return savedIds;
    }

    private Task<TimeEntry?> FindRunningAsync(Guid employeeId, CancellationToken cancellationToken) =>
        db.TimeEntries.FirstOrDefaultAsync(e => e.EmployeeId == employeeId && e.EndedAt == null, cancellationToken);

    /// <summary>The current instant, to whole seconds: the timer does not need more precision.</summary>
    private DateTimeOffset Now()
    {
        var now = timeProvider.GetUtcNow();
        return now.AddTicks(-(now.UtcTicks % TimeSpan.TicksPerSecond));
    }

    private Guid CurrentEmployeeId() =>
        currentUser.EmployeeId ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
}
