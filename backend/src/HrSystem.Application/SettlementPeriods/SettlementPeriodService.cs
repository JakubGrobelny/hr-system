using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Common;
using HrSystem.Domain.SettlementPeriods;
using HrSystem.Domain.TimeTracking;
using HrSystem.LaborLaw;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.SettlementPeriods;

public sealed record HolidayDto(DateOnly Date, string Name);

/// <summary>A calendar month as a settlement period: its working time norm and whether it is closed.</summary>
/// <param name="WorkingDays">Days from Monday to Friday that are not public holidays.</param>
/// <param name="NormHours">The working time norm of a full-time employee (art. 130 of the Labour Code).</param>
/// <param name="PendingTimesheets">Timesheets of weeks overlapping the month that wait for a decision; they block closing.</param>
/// <param name="RunningTimers">Timers started in the month or earlier that still run; they block closing.</param>
/// <param name="PendingAbsenceRequests">Absence requests overlapping the month that wait for a decision; they block closing.</param>
/// <param name="CanClose">The month has ended, is open and nothing blocks closing it.</param>
public sealed record SettlementPeriodDto(
    int Year,
    int Month,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    int NormHours,
    IReadOnlyList<HolidayDto> Holidays,
    DateTimeOffset? ClosedAt,
    EntityRef? ClosedBy,
    int PendingTimesheets,
    int RunningTimers,
    int PendingAbsenceRequests,
    bool CanClose);

/// <summary>
/// Settlement periods are calendar months. An administrator closes a month once it has ended; from
/// then on its time entries and absences cannot change, and neither can timesheets of weeks lying
/// entirely in closed months. Closing is final. The database enforces all of it (see
/// ClosedPeriodConfiguration).
/// </summary>
public sealed class SettlementPeriodService(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public const int MaxYear = 2100;

    public async Task<IReadOnlyList<SettlementPeriodDto>> GetYearAsync(int year, CancellationToken cancellationToken)
    {
        EnsureSupported(year);
        var (yearStart, yearEnd) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));

        var closures = await db.ClosedPeriods
            .AsNoTracking()
            .Where(p => p.StartDate >= yearStart && p.StartDate <= yearEnd)
            .Select(p => new
            {
                p.StartDate,
                p.ClosedAt,
                ClosedBy = new EntityRef(p.ClosedBy!.Id, p.ClosedBy.FirstName + " " + p.ClosedBy.LastName),
            })
            .ToListAsync(cancellationToken);

        // What blocks closing: few rows, so they are counted per month in memory.
        var pendingWeeks = await db.Timesheets
            .Where(t => t.Status == TimesheetStatus.Submitted && t.WeekStart >= yearStart.AddDays(-6) && t.WeekStart <= yearEnd)
            .Select(t => t.WeekStart)
            .ToListAsync(cancellationToken);
        var runningTimerDays = await db.TimeEntries
            .Where(e => e.EndedAt == null && e.WorkDate <= yearEnd)
            .Select(e => e.WorkDate)
            .ToListAsync(cancellationToken);
        var pendingAbsences = await db.AbsenceRequests
            .Where(r => r.Status == AbsenceRequestStatus.Pending && r.StartDate <= yearEnd && r.EndDate >= yearStart)
            .Select(r => new { r.StartDate, r.EndDate })
            .ToListAsync(cancellationToken);

        var today = timeProvider.GetBusinessToday();
        return Enumerable.Range(1, 12)
            .Select(month =>
            {
                var norm = WorkingTime.MonthNorm(year, month);
                var closure = closures.FirstOrDefault(c => c.StartDate == norm.Start);
                var pendingTimesheets = pendingWeeks.Count(week => week <= norm.End && week.AddDays(6) >= norm.Start);
                var runningTimers = runningTimerDays.Count(day => day <= norm.End);
                var pendingAbsenceRequests = pendingAbsences.Count(r => r.StartDate <= norm.End && r.EndDate >= norm.Start);

                return new SettlementPeriodDto(
                    year,
                    month,
                    norm.Start,
                    norm.End,
                    norm.WorkingDays,
                    norm.Hours,
                    norm.Holidays.Select(h => new HolidayDto(h.Date, h.Name)).ToList(),
                    closure?.ClosedAt,
                    closure?.ClosedBy,
                    pendingTimesheets,
                    runningTimers,
                    pendingAbsenceRequests,
                    CanClose: closure is null
                              && norm.End < today
                              && pendingTimesheets == 0
                              && runningTimers == 0
                              && pendingAbsenceRequests == 0);
            })
            .ToList();
    }

    public async Task<SettlementPeriodDto> CloseAsync(int year, int month, CancellationToken cancellationToken)
    {
        EnsureSupported(year);
        var me = currentUser.EmployeeId
                 ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
        var period = new ClosedPeriod(year, month, me, timeProvider.GetUtcNow());

        if (period.EndDate >= timeProvider.GetBusinessToday())
        {
            throw new DomainException("Only a month that has ended can be closed.");
        }

        if (await db.ClosedPeriods.AnyAsync(p => p.StartDate == period.StartDate, cancellationToken))
        {
            throw new ConflictException($"The settlement period {period.StartDate:yyyy-MM} is already closed.");
        }

        // A running timer would add entries to the period when stopped, and a timesheet waiting for a
        // decision could never get one: closing has to wait until they are finished.
        var runningTimers = await db.TimeEntries.CountAsync(e => e.EndedAt == null && e.WorkDate <= period.EndDate, cancellationToken);
        if (runningTimers > 0)
        {
            throw new DomainException(
                $"Timers started in the period or earlier are still running ({runningTimers}); they have to be stopped first.");
        }

        var pendingTimesheets = await db.Timesheets.CountAsync(
            t => t.Status == TimesheetStatus.Submitted
                 && t.WeekStart <= period.EndDate
                 && t.WeekStart >= period.StartDate.AddDays(-6),
            cancellationToken);
        if (pendingTimesheets > 0)
        {
            throw new DomainException(
                $"Timesheets of the period wait for a decision ({pendingTimesheets}); they have to be approved or rejected first.");
        }

        var pendingAbsenceRequests = await db.AbsenceRequests.CountAsync(
            r => r.Status == AbsenceRequestStatus.Pending && r.StartDate <= period.EndDate && r.EndDate >= period.StartDate,
            cancellationToken);
        if (pendingAbsenceRequests > 0)
        {
            throw new DomainException(
                $"Absence requests of the period wait for a decision ({pendingAbsenceRequests}); they have to be approved or rejected first.");
        }

        db.ClosedPeriods.Add(period);
        await db.SaveChangesAsync(cancellationToken);

        return (await GetYearAsync(year, cancellationToken))[month - 1];
    }

    private static void EnsureSupported(int year)
    {
        if (year < PolishCalendar.MinYear || year > MaxYear)
        {
            throw new DomainException($"Settlement periods are supported for the years {PolishCalendar.MinYear}–{MaxYear}.");
        }
    }
}
