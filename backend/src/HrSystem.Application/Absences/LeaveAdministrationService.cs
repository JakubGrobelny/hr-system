using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Employees;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Absences;

/// <summary>
/// HR's view of employees' leave: the balance of a year, all requests, and corrections such as leave
/// carried over from the previous year. Access is restricted to the HR role at the API level.
/// </summary>
public sealed class LeaveAdministrationService(
    IAppDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    LeaveBalances balances)
{
    public async Task<EmployeeLeaveDto> GetAsync(Guid employeeId, int year, CancellationToken cancellationToken)
    {
        LeaveBalances.EnsureSupported(year);
        var employee = await db.Employees
                           .Where(e => e.Id == employeeId)
                           .Select(e => new EntityRef(e.Id, e.FirstName + " " + e.LastName))
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw new NotFoundException(nameof(Employee), employeeId);

        var today = timeProvider.GetBusinessToday();
        var balance = await balances.GetAsync(employeeId, year, today, cancellationToken);

        var adjustments = await db.LeaveAdjustments
            .AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.Year == year)
            .OrderBy(a => a.CreatedAt)
            .Select(a => new LeaveAdjustmentDto(
                a.Id,
                a.Year,
                a.Minutes,
                a.Reason,
                new EntityRef(a.CreatedBy!.Id, a.CreatedBy.FirstName + " " + a.CreatedBy.LastName),
                a.CreatedAt))
            .ToListAsync(cancellationToken);

        var (yearStart, yearEnd) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        var requests = await db.AbsenceRequests
            .AsNoTracking()
            .Where(r => r.EmployeeId == employeeId && r.StartDate >= yearStart && r.StartDate <= yearEnd)
            .OrderByDescending(r => r.StartDate)
            .Select(r => new AbsenceRequestDto(
                r.Id,
                new EntityRef(r.Employee!.Id, r.Employee.FirstName + " " + r.Employee.LastName),
                r.Type,
                r.StartDate,
                r.EndDate,
                r.WorkingDays,
                r.WorkingMinutes,
                r.Comment,
                r.Status,
                r.CreatedAt,
                r.DecidedAt,
                r.DecidedBy == null ? null : new EntityRef(r.DecidedBy.Id, r.DecidedBy.FirstName + " " + r.DecidedBy.LastName),
                r.DecisionComment,
                r.CancelledAt,
                false,
                false))
            .ToListAsync(cancellationToken);

        return new EmployeeLeaveDto(employee, balance, adjustments, requests);
    }

    /// <summary>Adds a correction of the employee's leave in <paramref name="year"/>, e.g. leave carried over.</summary>
    public async Task<EmployeeLeaveDto> AddAdjustmentAsync(
        Guid employeeId, int year, CreateLeaveAdjustmentRequest request, CancellationToken cancellationToken)
    {
        LeaveBalances.EnsureSupported(year);
        var me = currentUser.EmployeeId
                 ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");

        if (!await db.Employees.AnyAsync(e => e.Id == employeeId, cancellationToken))
        {
            throw new NotFoundException(nameof(Employee), employeeId);
        }

        db.LeaveAdjustments.Add(new LeaveAdjustment(employeeId, year, request.Minutes, request.Reason, me, timeProvider.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(employeeId, year, cancellationToken);
    }
}
