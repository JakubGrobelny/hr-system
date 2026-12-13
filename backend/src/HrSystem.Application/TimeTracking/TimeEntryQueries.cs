using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Domain.Projects;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.TimeTracking;

internal static class TimeEntryQueries
{
    private sealed record Row(
        Guid Id,
        Guid ProjectId,
        string ProjectName,
        Guid ClientId,
        string ClientName,
        ProjectStatus ProjectStatus,
        bool WeekLocked,
        bool PeriodClosed,
        string Description,
        DateTimeOffset StartedAt,
        DateTimeOffset? EndedAt);

    /// <summary>
    /// Loads the entries as DTOs, ordered by start. Local dates and times are computed here rather
    /// than in SQL, with the same time zone rules as everywhere else in the application.
    /// </summary>
    public static async Task<List<TimeEntryDto>> ToDtosAsync(
        this IQueryable<TimeEntry> entries, IAppDbContext db, CancellationToken cancellationToken)
    {
        var rows = await entries
            .OrderBy(e => e.StartedAt)
            .Select(e => new Row(
                e.Id,
                e.ProjectId,
                e.Project!.Name,
                e.Project.ClientId,
                e.Project.Client!.Name,
                e.Project.Status,
                // The week's timesheet waits for approval or has been approved.
                db.Timesheets.Any(t => t.EmployeeId == e.EmployeeId
                                       && t.Status != TimesheetStatus.Rejected
                                       && t.WeekStart <= e.WorkDate
                                       && e.WorkDate <= t.WeekStart.AddDays(6)),
                db.ClosedPeriods.Any(p => p.StartDate <= e.WorkDate && e.WorkDate <= p.EndDate),
                e.Description,
                e.StartedAt,
                e.EndedAt))
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(ToDto);
    }

    private static TimeEntryDto ToDto(Row row)
    {
        var start = BusinessTime.ToBusinessDateTime(row.StartedAt);
        TimeOnly? endTime = row.EndedAt is { } endedAt ? BusinessTime.ToBusinessDateTime(endedAt).Time : null;

        return new TimeEntryDto(
            row.Id,
            new EntityRef(row.ProjectId, row.ProjectName),
            new EntityRef(row.ClientId, row.ClientName),
            row.Description,
            start.Date,
            start.Time,
            endTime,
            row.StartedAt,
            row.EndedAt,
            row.EndedAt is { } end ? (int)(end - row.StartedAt).TotalSeconds : null,
            IsEditable: !row.WeekLocked
                        && !row.PeriodClosed
                        && (row.ProjectStatus != ProjectStatus.Archived || row.EndedAt is null));
    }
}
