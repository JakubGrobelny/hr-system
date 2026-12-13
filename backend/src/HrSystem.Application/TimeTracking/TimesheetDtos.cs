using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Common;
using HrSystem.Domain.TimeTracking;

namespace HrSystem.Application.TimeTracking;

/// <summary>
/// An employee's week and its approval state. A week that has not been submitted yet has no
/// <see cref="Id"/> and no <see cref="Status"/>.
/// </summary>
/// <param name="DecisionComment">Why the timesheet was rejected.</param>
/// <param name="TotalSeconds">Finished entries of the week; a running timer is not counted.</param>
/// <param name="History">Status changes, oldest first.</param>
public sealed record TimesheetDto(
    Guid? Id,
    EntityRef Employee,
    DateOnly WeekStart,
    TimesheetStatus? Status,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DecidedAt,
    EntityRef? DecidedBy,
    string? DecisionComment,
    long TotalSeconds,
    IReadOnlyList<TimesheetHistoryDto> History);

public sealed record TimesheetHistoryDto(TimesheetStatus Status, DateTimeOffset ChangedAt, EntityRef ChangedBy, string? Comment);

/// <summary>A row of the approver's list.</summary>
public sealed record TimesheetSummaryDto(
    Guid Id,
    EntityRef Employee,
    DateOnly WeekStart,
    TimesheetStatus Status,
    DateTimeOffset SubmittedAt,
    long TotalSeconds);

/// <summary>A timesheet with its entries, for the employee or an approver.</summary>
/// <param name="CanDecide">Whether the signed-in user can approve or reject it now.</param>
public sealed record TimesheetDetailDto(TimesheetDto Timesheet, IReadOnlyList<TimeEntryDto> Entries, bool CanDecide);

public sealed record RejectTimesheetRequest([Required, MaxLength(Timesheet.CommentMaxLength)] string Comment);
