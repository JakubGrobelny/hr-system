using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Domain.Approvals;

/// <summary>
/// A deputy standing in for a manager (the principal) from <see cref="StartDate"/> to
/// <see cref="EndDate"/>: in that period the deputy decides on the timesheets and absence requests
/// of the principal's direct reports, as the principal does. An assignment is not changed or deleted;
/// it can only be revoked, so it stays as a record of who could decide when.
/// </summary>
public sealed class DeputyAssignment : Entity
{
    // Required by EF Core.
    private DeputyAssignment()
    {
    }

    public DeputyAssignment(
        Guid principalId, Guid deputyId, DateOnly startDate, DateOnly endDate, Guid createdById, DateTimeOffset createdAt)
    {
        if (principalId == deputyId)
        {
            throw new DomainException("Nobody can be their own deputy.");
        }

        if (endDate < startDate)
        {
            throw new DomainException("A deputy assignment cannot end before it starts.");
        }

        PrincipalId = principalId;
        DeputyId = deputyId;
        StartDate = startDate;
        EndDate = endDate;
        CreatedById = createdById;
        CreatedAt = createdAt;
    }

    /// <summary>The employee the deputy stands in for.</summary>
    public Guid PrincipalId { get; private init; }

    public Employee? Principal { get; private init; }

    public Guid DeputyId { get; private init; }

    public Employee? Deputy { get; private init; }

    /// <summary>The first day the deputy stands in.</summary>
    public DateOnly StartDate { get; private init; }

    /// <summary>The last day the deputy stands in.</summary>
    public DateOnly EndDate { get; private init; }

    /// <summary>The principal, or the HR employee who assigned the deputy.</summary>
    public Guid CreatedById { get; private init; }

    public Employee? CreatedBy { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? RevokedById { get; private set; }

    public Employee? RevokedBy { get; private set; }

    public static DeputyAssignmentStatus StatusOn(DateOnly startDate, DateOnly endDate, bool isRevoked, DateOnly today) =>
        isRevoked ? DeputyAssignmentStatus.Revoked
        : endDate < today ? DeputyAssignmentStatus.Ended
        : startDate > today ? DeputyAssignmentStatus.Upcoming
        : DeputyAssignmentStatus.Active;

    public DeputyAssignmentStatus StatusOn(DateOnly today) => StatusOn(StartDate, EndDate, RevokedAt is not null, today);

    /// <summary>Ends the assignment now, or cancels it before it starts.</summary>
    public void Revoke(Guid revokedById, DateOnly today, DateTimeOffset revokedAt)
    {
        switch (StatusOn(today))
        {
            case DeputyAssignmentStatus.Revoked:
                throw new DomainException("The deputy assignment has already been revoked.");
            case DeputyAssignmentStatus.Ended:
                throw new DomainException("The deputy assignment has already ended.");
        }

        RevokedAt = revokedAt;
        RevokedById = revokedById;
    }
}
