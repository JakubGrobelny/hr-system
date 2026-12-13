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
/// corrections, and the days taken by pending and approved requests. It is computed whenever it is
/// read, so nothing has to run on 1 January or at the end of a month for leave to accrue.
/// </summary>
public sealed class LeaveBalances(IAppDbContext db)
{
    public const int MaxYear = 2100;

    private sealed record Usage(AbsenceType Type, AbsenceRequestStatus Status, DateOnly StartDate, int WorkingDays);

    public static void EnsureSupported(int year)
    {
        if (year < PolishCalendar.MinYear || year > MaxYear)
        {
            throw new DomainException($"Leave is supported for the years {PolishCalendar.MinYear}–{MaxYear}.");
        }
    }

    /// <summary>The employee's leave in <paramref name="year"/>, as of <paramref name="today"/> kept within the year.</summary>
    public async Task<LeaveBalanceDto> GetAsync(Guid employeeId, int year, DateOnly today, CancellationToken cancellationToken)
    {
        var employment = await GetEmploymentAsync(employeeId, cancellationToken);
        var usage = await GetUsageAsync(employeeId, year, cancellationToken);
        var adjustmentDays = await SumAdjustmentsAsync(employeeId, year, cancellationToken);

        var (yearStart, yearEnd) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        var asOf = today < yearStart ? yearStart : today > yearEnd ? yearEnd : today;
        var entitlement = Leave.AnnualEntitlement(employment, year, asOf);
        var atYearEnd = Leave.AnnualEntitlement(employment, year, yearEnd);

        var annualLeave = usage.Where(u => AbsenceRequest.UsesAnnualLeave(u.Type)).ToList();
        var usedDays = annualLeave.Where(u => u.Status == AbsenceRequestStatus.Approved).Sum(u => u.WorkingDays);
        var pendingDays = annualLeave.Where(u => u.Status == AbsenceRequestStatus.Pending).Sum(u => u.WorkingDays);

        return new LeaveBalanceDto(
            year,
            asOf,
            entitlement.AnnualDays,
            entitlement.Days,
            atYearEnd.Days,
            entitlement.Basis,
            entitlement.Months,
            entitlement.HigherEntitlementFrom,
            adjustmentDays,
            usedDays,
            pendingDays,
            RemainingDays: entitlement.Days + adjustmentDays - usedDays - pendingDays,
            usage.Where(u => u.Type == AbsenceType.OnDemandLeave).Sum(u => u.WorkingDays),
            Leave.OnDemandDaysPerYear,
            usage.Where(u => u.Type == AbsenceType.ChildCareLeave).Sum(u => u.WorkingDays),
            Leave.ChildCareDaysPerYear);
    }

    /// <summary>
    /// Makes other requests for the employee's year wait until the caller's transaction ends, so that
    /// checking the leave left and saving a request happen as one step. Call it inside a transaction.
    /// </summary>
    public Task LockAsync(Guid employeeId, int year, CancellationToken cancellationToken) =>
        db.LockLeaveBalanceAsync(employeeId, year, cancellationToken);

    /// <summary>
    /// Checks that the employee has the leave a new request takes: annual leave, and the yearly limits
    /// of leave on demand and child care leave.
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
        var adjustmentDays = await SumAdjustmentsAsync(request.EmployeeId, year, cancellationToken);
        var annualLeave = usage
            .Where(u => AbsenceRequest.UsesAnnualLeave(u.Type))
            .Append(new Usage(request.Type, request.Status, request.StartDate, request.WorkingDays))
            .ToList();

        // Leave can be used once it has been acquired (in the first job it accrues month by month), so
        // the leave used up to each absence from the new one on has to fit in what the employee is
        // entitled to by the day that absence starts.
        foreach (var day in annualLeave.Select(u => u.StartDate).Where(d => d >= request.StartDate).Distinct().Order())
        {
            var used = annualLeave.Where(u => u.StartDate <= day).Sum(u => u.WorkingDays);
            var entitled = Leave.AnnualEntitlement(employment, year, day).Days + adjustmentDays;
            if (used > entitled)
            {
                throw new DomainException(
                    $"Not enough annual leave: by {day:yyyy-MM-dd} you are entitled to {entitled} days in {year}, and you would use {used}.");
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
                           .Select(e => new { e.HireDate, e.EmploymentEndDate, e.PriorSeniorityMonths, e.IsFirstJob })
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException(nameof(Employee), employeeId);

        return new LeaveEmployment(employee.HireDate, employee.EmploymentEndDate, employee.PriorSeniorityMonths, employee.IsFirstJob);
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
            .Select(r => new Usage(r.Type, r.Status, r.StartDate, r.WorkingDays))
            .ToListAsync(cancellationToken);
    }

    private Task<int> SumAdjustmentsAsync(Guid employeeId, int year, CancellationToken cancellationToken) =>
        db.LeaveAdjustments.Where(a => a.EmployeeId == employeeId && a.Year == year).SumAsync(a => a.Days, cancellationToken);
}
