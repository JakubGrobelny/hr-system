using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Common;
using HrSystem.Domain.Projects;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.TimeTracking;

/// <summary>The signed-in employee's own time entries, entered manually in the weekly timesheet.</summary>
public sealed class TimeEntryService(IAppDbContext db, ICurrentUser currentUser, TimeEntryRules rules)
{
    /// <summary>Active projects the signed-in employee is a member of.</summary>
    public async Task<IReadOnlyList<TimeTrackingProjectDto>> GetProjectsAsync(CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        return await db.Projects
            .AsNoTracking()
            .Where(p => p.Status == ProjectStatus.Active && p.Members.Any(m => m.EmployeeId == employeeId))
            .OrderBy(p => p.Client!.Name)
            .ThenBy(p => p.Name)
            .Select(p => new TimeTrackingProjectDto(p.Id, p.Name, new EntityRef(p.Client!.Id, p.Client.Name)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TimeEntryDto>> GetEntriesAsync(TimeEntryRangeQuery query, CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var (from, to) = (query.From!.Value, query.To!.Value);

        return await db.TimeEntries
            .AsNoTracking()
            .Where(e => e.EmployeeId == employeeId && e.WorkDate >= from && e.WorkDate <= to)
            .ToDtosAsync(db, cancellationToken);
    }

    public async Task<TimeEntryDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var entries = await db.TimeEntries
            .AsNoTracking()
            .Where(e => e.Id == id && e.EmployeeId == employeeId)
            .ToDtosAsync(db, cancellationToken);

        return entries.SingleOrDefault() ?? throw new NotFoundException(nameof(TimeEntry), id);
    }

    public async Task<TimeEntryDto> CreateAsync(SaveTimeEntryRequest request, CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var projectId = request.ProjectId!.Value;
        var (start, end) = ToInstants(request);

        await rules.EnsureCanRegisterTimeAsync(employeeId, projectId, cancellationToken);
        await rules.EnsureWeekNotLockedAsync(employeeId, request.Date!.Value, cancellationToken);
        var entry = new TimeEntry(employeeId, projectId, request.Description, start, end);
        await rules.EnsureNoOverlapAsync(employeeId, start, end, exceptId: null, cancellationToken);

        db.TimeEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(entry.Id, cancellationToken);
    }

    /// <summary>
    /// Changes a finished entry. Entries of a closed project stay editable (only new time cannot
    /// be registered in it), but cannot be moved to another closed project.
    /// </summary>
    public async Task<TimeEntryDto> UpdateAsync(Guid id, SaveTimeEntryRequest request, CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var entry = await FindOwnAsync(id, employeeId, cancellationToken);
        if (entry.IsRunning)
        {
            throw new DomainException("A running timer cannot be edited as an entry. Stop it first.");
        }

        await rules.EnsureEditableAsync(entry, cancellationToken);

        // Neither the week the entry is in nor the one it moves to may be locked.
        await rules.EnsureWeekNotLockedAsync(employeeId, entry.WorkDate, cancellationToken);
        await rules.EnsureWeekNotLockedAsync(employeeId, request.Date!.Value, cancellationToken);

        var projectId = request.ProjectId!.Value;
        if (projectId != entry.ProjectId)
        {
            await rules.EnsureCanRegisterTimeAsync(employeeId, projectId, cancellationToken);
        }

        var (start, end) = ToInstants(request);
        entry.Describe(projectId, request.Description);
        entry.Reschedule(start, end);
        await rules.EnsureNoOverlapAsync(employeeId, start, end, exceptId: id, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>Deletes an entry; deleting a running timer discards it.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var employeeId = CurrentEmployeeId();
        var entry = await FindOwnAsync(id, employeeId, cancellationToken);
        await rules.EnsureEditableAsync(entry, cancellationToken);
        await rules.EnsureWeekNotLockedAsync(employeeId, entry.WorkDate, cancellationToken);

        db.TimeEntries.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

    // Entries of other employees are reported as not found, not as forbidden: their existence is not disclosed.
    private async Task<TimeEntry> FindOwnAsync(Guid id, Guid employeeId, CancellationToken cancellationToken) =>
        await db.TimeEntries.FirstOrDefaultAsync(e => e.Id == id && e.EmployeeId == employeeId, cancellationToken)
        ?? throw new NotFoundException(nameof(TimeEntry), id);

    /// <summary>An end time of 00:00 means midnight at the end of the day.</summary>
    private static (DateTimeOffset Start, DateTimeOffset End) ToInstants(SaveTimeEntryRequest request)
    {
        var date = request.Date!.Value;
        var endTime = request.EndTime!.Value;
        var end = endTime == TimeOnly.MinValue
            ? BusinessTime.StartOfBusinessDay(date.AddDays(1))
            : BusinessTime.AtBusinessTime(date, endTime);

        return (BusinessTime.AtBusinessTime(date, request.StartTime!.Value), end);
    }

    private Guid CurrentEmployeeId() =>
        currentUser.EmployeeId ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
}
