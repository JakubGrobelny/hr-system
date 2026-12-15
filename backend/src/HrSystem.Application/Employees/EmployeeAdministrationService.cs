using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Employees;

/// <summary>
/// HR management of employee records: creating profiles, employment period, leave seniority, working
/// time, team, position and direct manager. Access is restricted to the HR role at the API level.
/// </summary>
public sealed class EmployeeAdministrationService(IAppDbContext db, TimeProvider timeProvider)
{
    /// <summary>All employees, including former ones.</summary>
    public async Task<IReadOnlyList<EmployeeHrDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await db.Employees
            .AsNoTracking()
            .OrderBy(e => e.LastName)
            .ThenBy(e => e.FirstName)
            .Select(EmployeeHrDto.Projection(timeProvider.GetBusinessToday()))
            .ToListAsync(cancellationToken);
    }

    public async Task<EmployeeHrDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await db.Employees
                   .AsNoTracking()
                   .Where(e => e.Id == id)
                   .Select(EmployeeHrDto.Projection(timeProvider.GetBusinessToday()))
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException(nameof(Employee), id);
    }

    public async Task<EmployeeHrDto> CreateAsync(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var employee = new Employee(request.FirstName, request.LastName, request.Email, request.HireDate!.Value);
        employee.SetEmploymentPeriod(request.HireDate.Value, request.EmploymentEndDate);
        employee.SetLeaveSeniority(request.PriorSeniorityMonths, request.IsFirstJob);
        employee.SetWorkingTime(request.WorkingTimeNumerator, request.WorkingTimeDenominator);

        if (await db.Employees.AnyAsync(e => e.Email == employee.Email, cancellationToken))
        {
            throw new ConflictException($"An employee with e-mail '{employee.Email}' already exists.");
        }

        await AssignAsync(employee, request.TeamId, request.PositionId, request.ManagerId, cancellationToken);

        db.Employees.Add(employee);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(employee.Id, cancellationToken);
    }

    public async Task<EmployeeHrDto> UpdateAsync(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var employee = await db.Employees.FirstOrDefaultAsync(e => e.Id == id, cancellationToken)
                       ?? throw new NotFoundException(nameof(Employee), id);

        employee.Rename(request.FirstName, request.LastName);
        employee.SetEmploymentPeriod(request.HireDate!.Value, request.EmploymentEndDate);
        employee.SetLeaveSeniority(request.PriorSeniorityMonths, request.IsFirstJob);
        employee.SetWorkingTime(request.WorkingTimeNumerator, request.WorkingTimeDenominator);
        await AssignAsync(employee, request.TeamId, request.PositionId, request.ManagerId, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(employee.Id, cancellationToken);
    }

    private async Task AssignAsync(Employee employee, Guid? teamId, Guid? positionId, Guid? managerId, CancellationToken cancellationToken)
    {
        if (teamId is not null && teamId != employee.TeamId
            && !await db.Teams.AnyAsync(t => t.Id == teamId, cancellationToken))
        {
            throw new DomainException("The selected team does not exist.");
        }

        if (positionId is not null && positionId != employee.PositionId
            && !await db.Positions.AnyAsync(p => p.Id == positionId, cancellationToken))
        {
            throw new DomainException("The selected position does not exist.");
        }

        employee.AssignTo(teamId, positionId);

        // Only a change of manager is validated, so that an employee whose manager has left
        // can still be edited until HR assigns a new one.
        if (managerId != employee.ManagerId)
        {
            employee.ReportTo(managerId);
            if (managerId is { } id)
            {
                await ValidateManagerAsync(employee.Id, id, cancellationToken);
            }
        }
    }

    /// <summary>
    /// The new manager has to exist, still be employed, and must not report (directly or
    /// indirectly) to the employee. The last rule is also enforced by a database trigger,
    /// which covers concurrent changes; this check gives a clear error message.
    /// </summary>
    private async Task ValidateManagerAsync(Guid employeeId, Guid managerId, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        var manager = await db.Employees
                          .Where(e => e.Id == managerId)
                          .Select(e => new { e.EmploymentEndDate })
                          .FirstOrDefaultAsync(cancellationToken)
                      ?? throw new DomainException("The selected manager does not exist.");

        if (manager.EmploymentEndDate < today)
        {
            throw new DomainException("The selected manager is no longer employed.");
        }

        var visited = new HashSet<Guid>();
        for (Guid? current = managerId; current is { } id && visited.Add(id);)
        {
            if (id == employeeId)
            {
                throw new DomainException("The selected manager reports to this employee, directly or indirectly.");
            }

            current = await db.Employees
                .Where(e => e.Id == id)
                .Select(e => e.ManagerId)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }
}
