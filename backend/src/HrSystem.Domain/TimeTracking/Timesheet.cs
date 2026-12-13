using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Domain.TimeTracking;

/// <summary>
/// An employee's week (Monday to Sunday) of time entries, submitted for approval. While it waits
/// for a decision or once it is approved, the week's entries cannot change; a rejected timesheet
/// unlocks them until it is submitted again.
/// </summary>
public sealed class Timesheet : Entity, IAuditableEntity
{
    public const int CommentMaxLength = 1000;

    // Required by EF Core.
    private Timesheet()
    {
    }

    /// <summary>Submits the week starting on <paramref name="weekStart"/> for the first time.</summary>
    public Timesheet(Guid employeeId, DateOnly weekStart, DateTimeOffset submittedAt)
    {
        if (weekStart.DayOfWeek != DayOfWeek.Monday)
        {
            throw new DomainException("A timesheet week starts on a Monday.");
        }

        EmployeeId = employeeId;
        WeekStart = weekStart;
        Status = TimesheetStatus.Submitted;
        SubmittedAt = submittedAt;
    }

    public Guid EmployeeId { get; private init; }

    public Employee? Employee { get; private set; }

    /// <summary>Monday of the week.</summary>
    public DateOnly WeekStart { get; private init; }

    public DateOnly WeekEnd => WeekStart.AddDays(6);

    public TimesheetStatus Status { get; private set; }

    /// <summary>When the timesheet was last submitted.</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>When it was approved or rejected; null while it waits for a decision.</summary>
    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedById { get; private set; }

    public Employee? DecidedBy { get; private set; }

    /// <summary>Why the timesheet was rejected (the corrections needed); only for rejected timesheets.</summary>
    public string? DecisionComment { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Submits a rejected timesheet again, after its entries have been corrected.</summary>
    public void Resubmit(DateTimeOffset submittedAt)
    {
        switch (Status)
        {
            case TimesheetStatus.Submitted:
                throw new DomainException("The timesheet has already been submitted and waits for a decision.");
            case TimesheetStatus.Approved:
                throw new DomainException("The timesheet has already been approved.");
        }

        Status = TimesheetStatus.Submitted;
        SubmittedAt = submittedAt;
        DecidedAt = null;
        DecidedById = null;
        DecisionComment = null;
    }

    public void Approve(Guid approverId, DateTimeOffset decidedAt)
    {
        EnsureCanBeDecidedBy(approverId);
        Status = TimesheetStatus.Approved;
        DecidedAt = decidedAt;
        DecidedById = approverId;
        DecisionComment = null;
    }

    /// <param name="comment">The corrections the employee has to make; required.</param>
    public void Reject(Guid approverId, string comment, DateTimeOffset decidedAt)
    {
        var reason = Guard.Required(comment, nameof(comment), CommentMaxLength);
        EnsureCanBeDecidedBy(approverId);
        Status = TimesheetStatus.Rejected;
        DecidedAt = decidedAt;
        DecidedById = approverId;
        DecisionComment = reason;
    }

    private void EnsureCanBeDecidedBy(Guid approverId)
    {
        if (Status != TimesheetStatus.Submitted)
        {
            throw new DomainException(Status == TimesheetStatus.Approved
                ? "The timesheet has already been approved."
                : "The timesheet has been rejected and waits for corrections.");
        }

        if (approverId == EmployeeId)
        {
            throw new DomainException("Employees cannot decide on their own timesheets.");
        }
    }
}
