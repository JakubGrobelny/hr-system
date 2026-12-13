using System.Diagnostics.CodeAnalysis;
using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;
using HrSystem.Domain.Projects;

namespace HrSystem.Domain.TimeTracking;

/// <summary>
/// Time an employee worked on a project, from <see cref="StartedAt"/> to <see cref="EndedAt"/>.
/// An entry without an end is a running timer. An entry never spans midnight in the company's
/// time zone; a timer running past midnight is split when it is stopped.
/// </summary>
public sealed class TimeEntry : Entity, IAuditableEntity
{
    public const int DescriptionMaxLength = 500;

    // Required by EF Core.
    private TimeEntry()
    {
        Description = null!;
    }

    public TimeEntry(Guid employeeId, Guid projectId, string description, DateTimeOffset startedAt, DateTimeOffset? endedAt)
    {
        EmployeeId = employeeId;
        Describe(projectId, description);
        Reschedule(startedAt, endedAt);
    }

    public Guid EmployeeId { get; private init; }

    public Employee? Employee { get; private set; }

    public Guid ProjectId { get; private set; }

    public Project? Project { get; private set; }

    /// <summary>What the employee worked on.</summary>
    public string Description { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>Null while the timer is running.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>
    /// The business day of the entry: the date of <see cref="StartedAt"/> in the company's time zone.
    /// Computed by the database (generated column).
    /// </summary>
    public DateOnly WorkDate { get; private set; }

    public bool IsRunning => EndedAt is null;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    [MemberNotNull(nameof(Description))]
    public void Describe(Guid projectId, string description)
    {
        ProjectId = projectId;
        Description = Guard.Required(description, nameof(description), DescriptionMaxLength);
    }

    public void Reschedule(DateTimeOffset startedAt, DateTimeOffset? endedAt)
    {
        if (endedAt <= startedAt)
        {
            throw new DomainException("A time entry has to end after it starts.");
        }

        StartedAt = startedAt;
        EndedAt = endedAt;
    }

    public void Stop(DateTimeOffset endedAt)
    {
        if (!IsRunning)
        {
            throw new DomainException("The timer is not running.");
        }

        Reschedule(StartedAt, endedAt);
    }
}
