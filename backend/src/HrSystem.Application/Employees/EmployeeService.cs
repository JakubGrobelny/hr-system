using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Employees;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Employees;

/// <summary>Employee directory and profiles, available to every signed-in user.</summary>
public sealed class EmployeeService(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public async Task<EmployeeDto> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var employeeId = currentUser.EmployeeId
            ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");

        return await GetByIdAsync(employeeId, cancellationToken);
    }

    public async Task<EmployeeDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await db.Employees
                   .AsNoTracking()
                   .Where(e => e.Id == id)
                   .Select(EmployeeDto.Projection(timeProvider.GetBusinessToday()))
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException(nameof(Employee), id);
    }

    /// <summary>
    /// Searches the directory. Every word of <see cref="EmployeeSearchQuery.Search"/> has to occur in
    /// the first name, last name or e-mail (case-insensitively). Former employees are left out
    /// unless requested.
    /// </summary>
    public async Task<IReadOnlyList<EmployeeDto>> SearchAsync(EmployeeSearchQuery query, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        var employees = db.Employees.AsNoTracking();

        if (!query.IncludeFormer)
        {
            employees = employees.Where(e => e.EmploymentEndDate == null || e.EmploymentEndDate >= today);
        }

        if (query.TeamId is { } teamId)
        {
            employees = employees.Where(e => e.TeamId == teamId);
        }

        if (query.PositionId is { } positionId)
        {
            employees = employees.Where(e => e.PositionId == positionId);
        }

        if (query.ManagerId is { } managerId)
        {
            employees = employees.Where(e => e.ManagerId == managerId);
        }

        var words = (query.Search ?? string.Empty).ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var word in words)
        {
            employees = employees.Where(e =>
                e.FirstName.ToLower().Contains(word) || e.LastName.ToLower().Contains(word) || e.Email.Contains(word));
        }

        return await employees
            .OrderBy(e => e.LastName)
            .ThenBy(e => e.FirstName)
            .Select(EmployeeDto.Projection(today))
            .ToListAsync(cancellationToken);
    }
}
