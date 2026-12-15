using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Domain.Absences;

/// <summary>
/// An employee's request for an absence on whole days, decided by their approver. Its type and
/// period cannot change: to change them, the employee cancels it and asks again. Pending and
/// approved requests of an employee do not overlap.
/// </summary>
public sealed class AbsenceRequest : Entity, IAuditableEntity
{
    public const int CommentMaxLength = 1000;

    // Required by EF Core.
    private AbsenceRequest()
    {
    }

    /// <param name="workingDays">
    /// The working days of the period, which the absence takes; the application counts them from the
    /// holiday calendar.
    /// </param>
    /// <param name="workingMinutes">
    /// The minutes the employee would have worked on those days: their daily working time on each.
    /// </param>
    /// <param name="comment">The employee's note for the approver; optional.</param>
    public AbsenceRequest(
        Guid employeeId, AbsenceType type, DateOnly startDate, DateOnly endDate, int workingDays, int workingMinutes, string? comment)
    {
        if (endDate < startDate)
        {
            throw new DomainException("The absence cannot end before it starts.");
        }

        // A year's leave is settled separately, so every request belongs to one year.
        if (startDate.Year != endDate.Year)
        {
            throw new DomainException("An absence cannot span two calendar years: submit a request for each year.");
        }

        if (workingDays < 1)
        {
            throw new DomainException("The period has no working days.");
        }

        if (workingDays > endDate.DayNumber - startDate.DayNumber + 1)
        {
            throw new ArgumentOutOfRangeException(nameof(workingDays), workingDays, "The period does not have that many days.");
        }

        if (workingMinutes < workingDays
            || workingMinutes % workingDays != 0
            || workingMinutes / workingDays > Employee.MinutesPerFullDay)
        {
            throw new ArgumentOutOfRangeException(
                nameof(workingMinutes), workingMinutes, "The absence takes the same working time, at most 8 hours, on each of its days.");
        }

        EmployeeId = employeeId;
        Type = type;
        StartDate = startDate;
        EndDate = endDate;
        WorkingDays = workingDays;
        WorkingMinutes = workingMinutes;
        Comment = Guard.Optional(comment, nameof(comment), CommentMaxLength);
        Status = AbsenceRequestStatus.Pending;
    }

    public Guid EmployeeId { get; private init; }

    public Employee? Employee { get; private set; }

    public AbsenceType Type { get; private init; }

    /// <summary>The first day of the absence.</summary>
    public DateOnly StartDate { get; private init; }

    /// <summary>The last day of the absence, included.</summary>
    public DateOnly EndDate { get; private init; }

    /// <summary>The working days of the period: the days it takes.</summary>
    public int WorkingDays { get; private init; }

    /// <summary>
    /// The working time of those days, as it was when the absence was requested: the leave it takes
    /// (art. 154² §1), which is counted in hours.
    /// </summary>
    public int WorkingMinutes { get; private init; }

    public string? Comment { get; private init; }

    public AbsenceRequestStatus Status { get; private set; }

    /// <summary>When it was approved or rejected.</summary>
    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedById { get; private set; }

    public Employee? DecidedBy { get; private set; }

    /// <summary>Why the request was rejected; only for rejected requests.</summary>
    public string? DecisionComment { get; private set; }

    /// <summary>When the employee withdrew it.</summary>
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>When the request was submitted.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Whether the type uses the annual leave: annual leave and leave on demand.</summary>
    public static bool UsesAnnualLeave(AbsenceType type) => type is AbsenceType.AnnualLeave or AbsenceType.OnDemandLeave;

    /// <summary>Pending and approved requests take their days; rejected and cancelled ones do not.</summary>
    public bool IsActive => Status is AbsenceRequestStatus.Pending or AbsenceRequestStatus.Approved;

    /// <summary>Whether the employee can still withdraw it on <paramref name="today"/>.</summary>
    public bool CanBeCancelled(DateOnly today) =>
        Status == AbsenceRequestStatus.Pending || (Status == AbsenceRequestStatus.Approved && StartDate > today);

    public void Approve(Guid approverId, DateTimeOffset decidedAt)
    {
        EnsureCanBeDecidedBy(approverId);
        Status = AbsenceRequestStatus.Approved;
        DecidedAt = decidedAt;
        DecidedById = approverId;
    }

    /// <param name="comment">Why the request is refused; required.</param>
    public void Reject(Guid approverId, string comment, DateTimeOffset decidedAt)
    {
        var reason = Guard.Required(comment, nameof(comment), CommentMaxLength);
        EnsureCanBeDecidedBy(approverId);
        Status = AbsenceRequestStatus.Rejected;
        DecidedAt = decidedAt;
        DecidedById = approverId;
        DecisionComment = reason;
    }

    /// <summary>
    /// Withdraws the request: a pending one at any time, an approved one only before the absence
    /// starts. An approved request keeps who approved it.
    /// </summary>
    public void Cancel(DateOnly today, DateTimeOffset cancelledAt)
    {
        if (!CanBeCancelled(today))
        {
            throw new DomainException(Status switch
            {
                AbsenceRequestStatus.Approved => "An approved absence can be cancelled only before it starts.",
                AbsenceRequestStatus.Rejected => "The request has been rejected.",
                _ => "The request has already been cancelled.",
            });
        }

        Status = AbsenceRequestStatus.Cancelled;
        CancelledAt = cancelledAt;
    }

    private void EnsureCanBeDecidedBy(Guid approverId)
    {
        if (Status != AbsenceRequestStatus.Pending)
        {
            throw new DomainException(Status switch
            {
                AbsenceRequestStatus.Approved => "The request has already been approved.",
                AbsenceRequestStatus.Rejected => "The request has already been rejected.",
                _ => "The request has been cancelled.",
            });
        }

        if (approverId == EmployeeId)
        {
            throw new DomainException("Employees cannot decide on their own requests.");
        }
    }
}
