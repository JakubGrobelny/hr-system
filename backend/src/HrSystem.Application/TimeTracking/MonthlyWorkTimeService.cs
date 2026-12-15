using HrSystem.Application.Abstractions;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Application.SettlementPeriods;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Common;
using HrSystem.LaborLaw;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.TimeTracking;

/// <summary>The signed-in employee's working time in a calendar month (a settlement period).</summary>
/// <param name="WorkingDays">Days from Monday to Friday that are not public holidays.</param>
/// <param name="WorkingTimeNumerator">The employee's working time fraction, e.g. 3 of 3/4.</param>
/// <param name="WorkingTimeDenominator">The denominator of the fraction, e.g. 4 of 3/4.</param>
/// <param name="NormMinutes">The employee's norm: the full-time norm (art. 130) times their working time fraction.</param>
/// <param name="AbsenceMinutes">
/// The working time of the employee's approved absences in the month, which lowers the time they
/// have to work (art. 130 §3).
/// </param>
/// <param name="WorkedSeconds">Finished time entries of the month; a running timer does not count yet.</param>
public sealed record MonthlyWorkTimeDto(
    int Year,
    int Month,
    int WorkingDays,
    int WorkingTimeNumerator,
    int WorkingTimeDenominator,
    int NormMinutes,
    int AbsenceMinutes,
    long WorkedSeconds);

public sealed class MonthlyWorkTimeService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<MonthlyWorkTimeDto> GetAsync(int year, int month, CancellationToken cancellationToken)
    {
        var me = currentUser.EmployeeId
                 ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
        if (year < PolishCalendar.MinYear || year > SettlementPeriodService.MaxYear || month is < 1 or > 12)
        {
            throw new DomainException($"Working time norms are supported for the years {PolishCalendar.MinYear}–{SettlementPeriodService.MaxYear}.");
        }

        var norm = WorkingTime.MonthNorm(year, month);
        var employee = await db.Employees
            .Where(e => e.Id == me)
            .Select(e => new { e.WorkingTimeNumerator, e.WorkingTimeDenominator })
            .SingleAsync(cancellationToken);
        var fraction = new WorkingTimeFraction(employee.WorkingTimeNumerator, employee.WorkingTimeDenominator);

        // Each absence takes the working time it was requested with on each of its working days.
        var absences = await db.AbsenceRequests
            .Where(r => r.EmployeeId == me
                        && r.Status == AbsenceRequestStatus.Approved
                        && r.StartDate <= norm.End
                        && r.EndDate >= norm.Start)
            .Select(r => new { r.StartDate, r.EndDate, DailyMinutes = r.WorkingMinutes / r.WorkingDays })
            .ToListAsync(cancellationToken);
        var absenceMinutes = absences.Sum(r =>
            Leave.WorkingDays(Max(r.StartDate, norm.Start), Min(r.EndDate, norm.End)) * r.DailyMinutes);

        var entries = await db.TimeEntries
            .Where(e => e.EmployeeId == me && e.WorkDate >= norm.Start && e.WorkDate <= norm.End && e.EndedAt != null)
            .Select(e => new { e.StartedAt, e.EndedAt })
            .ToListAsync(cancellationToken);
        var workedSeconds = entries.Sum(e => (long)(e.EndedAt!.Value - e.StartedAt).TotalSeconds);

        return new MonthlyWorkTimeDto(
            year,
            month,
            norm.WorkingDays,
            fraction.Numerator,
            fraction.Denominator,
            WorkingTime.NormMinutes(norm, fraction),
            absenceMinutes,
            workedSeconds);
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
