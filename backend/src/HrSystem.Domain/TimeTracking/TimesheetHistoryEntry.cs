using HrSystem.Domain.Employees;

namespace HrSystem.Domain.TimeTracking;

/// <summary>
/// One change of a timesheet's status: who submitted, approved or rejected it, when, and with
/// what comment. Rows are written by the database (trigger <c>trg_timesheets_history</c>) and are
/// only read by the application.
/// </summary>
public sealed class TimesheetHistoryEntry
{
    // Created by the database only.
    private TimesheetHistoryEntry()
    {
    }

    public long Id { get; private init; }

    public Guid TimesheetId { get; private init; }

    public TimesheetStatus Status { get; private init; }

    public DateTimeOffset ChangedAt { get; private init; }

    /// <summary>The employee who submitted the timesheet, or the approver who decided on it.</summary>
    public Guid ChangedById { get; private init; }

    public Employee? ChangedBy { get; private init; }

    /// <summary>The rejection comment.</summary>
    public string? Comment { get; private init; }
}
