using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Common;
using HrSystem.Domain.TimeTracking;

namespace HrSystem.Application.TimeTracking;

/// <summary>
/// A time entry. <see cref="Date"/>, <see cref="StartTime"/> and <see cref="EndTime"/> are in the
/// company's time zone; an <see cref="EndTime"/> of 00:00 means midnight at the end of the day.
/// </summary>
/// <param name="EndTime">Null while the timer is running.</param>
/// <param name="DurationSeconds">Null while the timer is running.</param>
/// <param name="IsEditable">
/// False for entries of an archived project, of a closed settlement period, and of a week whose
/// timesheet waits for approval or has been approved.
/// </param>
public sealed record TimeEntryDto(
    Guid Id,
    EntityRef Project,
    EntityRef Client,
    string Description,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly? EndTime,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int? DurationSeconds,
    bool IsEditable)
{
    public bool IsRunning => EndedAt is null;
}

/// <summary>A project the signed-in employee can register time in.</summary>
public sealed record TimeTrackingProjectDto(Guid Id, string Name, EntityRef Client);

/// <summary>Entries whose business day falls between <see cref="From"/> and <see cref="To"/>, inclusive.</summary>
public sealed record TimeEntryRangeQuery([Required] DateOnly? From, [Required] DateOnly? To) : IValidatableObject
{
    public const int MaxDays = 62;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is { } from && To is { } to && (to < from || to.DayNumber - from.DayNumber >= MaxDays))
        {
            yield return new ValidationResult(
                $"The range has to end on or after its start and cover at most {MaxDays} days.", [nameof(To)]);
        }
    }
}

/// <summary>
/// A manually entered time entry. The times are in the company's time zone; an
/// <see cref="EndTime"/> of 00:00 means midnight at the end of <see cref="Date"/>.
/// </summary>
public sealed record SaveTimeEntryRequest(
    [Required] Guid? ProjectId,
    [Required, MaxLength(TimeEntry.DescriptionMaxLength)] string Description,
    [Required] DateOnly? Date,
    [Required] TimeOnly? StartTime,
    [Required] TimeOnly? EndTime);

/// <summary>Project and description of the timer, when starting it or while it runs.</summary>
public sealed record TimerRequest(
    [Required] Guid? ProjectId,
    [Required, MaxLength(TimeEntry.DescriptionMaxLength)] string Description);
