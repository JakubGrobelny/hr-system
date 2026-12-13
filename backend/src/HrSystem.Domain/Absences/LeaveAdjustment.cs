using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Domain.Absences;

/// <summary>
/// A correction of an employee's annual leave in a year, entered by HR: e.g. unused leave carried
/// over from the previous year (+), or leave already taken at a previous employer this year (−).
/// Corrections are not changed or deleted; a wrong one is reversed by another.
/// </summary>
public sealed class LeaveAdjustment : Entity
{
    public const int ReasonMaxLength = 500;

    /// <summary>The largest correction in either direction.</summary>
    public const int MaxDays = 100;

    // Required by EF Core.
    private LeaveAdjustment()
    {
        Reason = null!;
    }

    public LeaveAdjustment(Guid employeeId, int year, int days, string reason, Guid createdById, DateTimeOffset createdAt)
    {
        if (days == 0 || Math.Abs(days) > MaxDays)
        {
            throw new DomainException($"A correction is from 1 to {MaxDays} days, added or taken away.");
        }

        EmployeeId = employeeId;
        Year = year;
        Days = days;
        Reason = Guard.Required(reason, nameof(reason), ReasonMaxLength);
        CreatedById = createdById;
        CreatedAt = createdAt;
    }

    public Guid EmployeeId { get; private init; }

    public Employee? Employee { get; private init; }

    /// <summary>The year whose leave it corrects.</summary>
    public int Year { get; private init; }

    /// <summary>Days added (positive) or taken away (negative).</summary>
    public int Days { get; private init; }

    public string Reason { get; private init; }

    /// <summary>The HR employee who entered it.</summary>
    public Guid CreatedById { get; private init; }

    public Employee? CreatedBy { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }
}
