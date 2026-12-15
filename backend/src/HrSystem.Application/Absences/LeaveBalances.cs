using HrSystem.Application.Abstractions;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;
using HrSystem.LaborLaw;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Absences;

/// <summary>
/// Employees' annual leave: the entitlement from the labour law library (<see cref="Leave"/>), HR's
/// corrections, and the leave taken by pending and approved requests. It is computed whenever it is
/// read, so nothing has to run on 1 January or at the end of a month for leave to accrue.
/// </summary>
/// <remarks>
/// Leave is counted in minutes (art. 154² §1–2): the entitlement at 8 hours a day, and each request at
/// the employee's working time on its days, fixed when it is submitted. The entitlement follows the
/// employee's current working time fraction for the whole year; after a change during the year HR
/// enters a correction for the months before it.
/// </remarks>
public sealed class LeaveBalances(IAppDbContext db)
{
    public const int MaxYear = 2100;

    private sealed record Usage(AbsenceType Type, AbsenceRequestStatus Status, DateOnly StartDate, int WorkingDays, int WorkingMinutes);

    public static void EnsureSupported(int year)
    {
        if (year < PolishCalendar.MinYear || year > MaxYear)
        {
            throw new DomainException($"Leave is supported for the years {PolishCalendar.MinYear}–{MaxYear}.");
        }
    }

    /// <summary>Minutes as hours for messages, e.g. "80 h" or "26 h 40 min".</summary>
    public static string FormatHours(int minutes)
    {
        var (sign, absolute) = (minutes < 0 ? "-" : "", Math.Abs(minutes));
        return absolute % 60 == 0 ? $"{sign}{absolute / 60} h" : $"{sign}{absolute / 60} h {absolute % 60} min";
    }

    /// <summary>The employee's leave in <paramref name="year"/>, as of <paramref name="today"/> kept within the year.</summary>
    public async Task<LeaveBalanceDto> GetAsync(Guid employeeId, int year, DateOnly today, CancellationToken cancellationToken)
    {
        var employment = await GetEmploymentAsync(employeeId, cancellationToken);
        var usage = await GetUsageAsync(employeeId, year, cancellationToken);
        var adjustmentMinutes = await SumAdjustmentsAsync(employeeId, year, cancellationToken);

        var (yearStart, yearEnd) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        var asOf = today < yearStart ? yearStart : today > yearEnd ? yearEnd : today;
        var entitlement = Leave.AnnualEntitlement(employment, year, asOf);
        var atYearEnd = Leave.AnnualEntitlement(employment, year, yearEnd);

        var annualLeave = usage.Where(u => AbsenceRequest.UsesAnnualLeave(u.Type)).ToList();
        var usedMinutes = annualLeave.Where(u => u.Status == AbsenceRequestStatus.Approved).Sum(u => u.WorkingMinutes);
        var pendingMinutes = annualLeave.Where(u => u.Status == AbsenceRequestStatus.Pending).Sum(u => u.WorkingMinutes);

        return new LeaveBalanceDto(
            year,
            asOf,
            employment.WorkingTime.Numerator,
            employment.WorkingTime.Denominator,
            employment.WorkingTime.DailyMinutes,
            entitlement.AnnualDays,
            entitlement.Days,
            entitlement.Minutes,
            atYearEnd.Minutes,
            entitlement.Basis,
            entitlement.Months,
            entitlement.HigherEntitlementFrom,
            adjustmentMinutes,
            usedMinutes,
            pendingMinutes,
            RemainingMinutes: entitlement.Minutes + adjustmentMinutes - usedMinutes - pendingMinutes,
            usage.Where(u => u.Type == AbsenceType.OnDemandLeave).Sum(u => u.WorkingDays),
            Leave.OnDemandDaysPerYear,
            usage.Where(u => u.Type == AbsenceType.ChildCareLeave).Sum(u => u.WorkingDays),
            Leave.ChildCareDaysPerYear);
    }

    /// <summary>The employee's working time fraction, for computing what a new absence takes.</summary>
    public async Task<WorkingTimeFraction> GetWorkingTimeAsync(Guid employeeId, CancellationToken cancellationToken) =>
        (await GetEmploymentAsync(employeeId, cancellationToken)).WorkingTime;

    /// <summary>
    /// Makes other requests for the employee's year wait until the caller's transaction ends, so that
    /// checking the leave left and saving a request happen as one step. Call it inside a transaction.
    /// </summary>
    public Task LockAsync(Guid employeeId, int year, CancellationToken cancellationToken) =>
        db.LockLeaveBalanceAsync(employeeId, year, cancellationToken);

    /// <summary>
    /// Checks that the employee has the leave a new request takes: annual leave, and the yearly limits
    /// of leave on demand and child care leave (counted in days).
    /// </summary>
    public async Task EnsureAvailableAsync(AbsenceRequest request, CancellationToken cancellationToken)
    {
        var year = request.StartDate.Year;
        var usage = await GetUsageAsync(request.EmployeeId, year, cancellationToken);

        EnsureWithinYearlyLimit(usage, request, AbsenceType.OnDemandLeave, Leave.OnDemandDaysPerYear, "Leave on demand");
        EnsureWithinYearlyLimit(usage, request, AbsenceType.ChildCareLeave, Leave.ChildCareDaysPerYear, "Child care leave");

        if (!AbsenceRequest.UsesAnnualLeave(request.Type))
        {
            return;
        }

        var employment = await GetEmploymentAsync(request.EmployeeId, cancellationToken);
        var adjustmentMinutes = await SumAdjustmentsAsync(request.EmployeeId, year, cancellationToken);
        var annualLeave = usage
            .Where(u => AbsenceRequest.UsesAnnualLeave(u.Type))
            .Append(new Usage(request.Type, request.Status, request.StartDate, request.WorkingDays, request.WorkingMinutes))
            .ToList();

        // Leave can be used once it has been acquired (in the first job it accrues month by month), so
        // the leave used up to each absence from the new one on has to fit in what the employee is
        // entitled to by the day that absence starts.
        foreach (var day in annualLeave.Select(u => u.StartDate).Where(d => d >= request.StartDate).Distinct().Order())
        {
            var used = annualLeave.Where(u => u.StartDate <= day).Sum(u => u.WorkingMinutes);
            var entitled = Leave.AnnualEntitlement(employment, year, day).Minutes + adjustmentMinutes;
            if (used > entitled)
            {
                throw new DomainException(
                    $"Not enough annual leave: by {day:yyyy-MM-dd} you are entitled to {FormatHours(entitled)} in {year}, and you would use {FormatHours(used)}.");
            }
        }
    }

    private static void EnsureWithinYearlyLimit(
        IReadOnlyList<Usage> usage, AbsenceRequest request, AbsenceType type, int limit, string name)
    {
        if (request.Type != type)
        {
            return;
        }

        var taken = usage.Where(u => u.Type == type).Sum(u => u.WorkingDays);
        if (taken + request.WorkingDays > limit)
        {
            throw new DomainException(
                $"{name} is limited to {limit} days a year; {Math.Max(0, limit - taken)} left in {request.StartDate.Year}.");
        }
    }

    private async Task<LeaveEmployment> GetEmploymentAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var employee = await db.Employees
                           .Where(e => e.Id == employeeId)
                           .Select(e => new
                           {
                               e.HireDate,
                               e.EmploymentEndDate,
                               e.PriorSeniorityMonths,
                               e.IsFirstJob,
                               e.WorkingTimeNumerator,
                               e.WorkingTimeDenominator,
                           })
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException(nameof(Employee), employeeId);

        return new LeaveEmployment(
            employee.HireDate,
            employee.EmploymentEndDate,
            employee.PriorSeniorityMonths,
            employee.IsFirstJob,
            new WorkingTimeFraction(employee.WorkingTimeNumerator, employee.WorkingTimeDenominator));
    }

    /// <summary>The pending and approved requests of the year; a request lies within one year.</summary>
    private async Task<List<Usage>> GetUsageAsync(Guid employeeId, int year, CancellationToken cancellationToken)
    {
        var (yearStart, yearEnd) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        return await db.AbsenceRequests
            .Where(r => r.EmployeeId == employeeId
                        && r.StartDate >= yearStart
                        && r.StartDate <= yearEnd
                        && (r.Status == AbsenceRequestStatus.Pending || r.Status == AbsenceRequestStatus.Approved))
            .Select(r => new Usage(r.Type, r.Status, r.StartDate, r.WorkingDays, r.WorkingMinutes))
            .ToListAsync(cancellationToken);
    }

    private Task<int> SumAdjustmentsAsync(Guid employeeId, int year, CancellationToken cancellationToken) =>
        db.LeaveAdjustments.Where(a => a.EmployeeId == employeeId && a.Year == year).SumAsync(a => a.Minutes, cancellationToken);
}
