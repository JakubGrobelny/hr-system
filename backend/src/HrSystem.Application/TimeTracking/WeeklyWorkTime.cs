namespace HrSystem.Application.TimeTracking;

/// <summary>
/// Time an employee worked in a week, from the database view <c>weekly_work_time</c> (finished
/// entries only; a running timer does not count yet). Read-only.
/// </summary>
public sealed class WeeklyWorkTime
{
    public Guid EmployeeId { get; private init; }

    /// <summary>Monday of the week.</summary>
    public DateOnly WeekStart { get; private init; }

    public int EntryCount { get; private init; }

    public long TotalSeconds { get; private init; }
}
