using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Domain.SettlementPeriods;

/// <summary>
/// A settlement period (a calendar month) closed by an administrator. Time entries of its days and
/// timesheets of weeks that lie entirely in closed periods cannot change any more. Closing is final:
/// the database refuses to change or delete the row.
/// </summary>
public sealed class ClosedPeriod : Entity
{
    // Required by EF Core.
    private ClosedPeriod()
    {
    }

    public ClosedPeriod(int year, int month, Guid closedById, DateTimeOffset closedAt)
    {
        if (month is < 1 or > 12)
        {
            throw new DomainException("A month is a number from 1 to 12.");
        }

        StartDate = new DateOnly(year, month, 1);
        EndDate = StartDate.AddMonths(1).AddDays(-1);
        ClosedById = closedById;
        ClosedAt = closedAt;
    }

    /// <summary>The first day of the month.</summary>
    public DateOnly StartDate { get; private init; }

    /// <summary>The last day of the month, included.</summary>
    public DateOnly EndDate { get; private init; }

    public DateTimeOffset ClosedAt { get; private init; }

    public Guid ClosedById { get; private init; }

    public Employee? ClosedBy { get; private set; }
}
