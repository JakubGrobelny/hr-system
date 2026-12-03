using System.Linq.Expressions;
using HrSystem.Application.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Application.Employees;

/// <summary>Employee record as managed by HR: the public profile plus the employment period.</summary>
public sealed record EmployeeHrDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    EntityRef? Team,
    EntityRef? Position,
    EntityRef? Manager,
    DateOnly HireDate,
    DateOnly? EmploymentEndDate)
{
    public static Expression<Func<Employee, EmployeeHrDto>> Projection(DateOnly today) =>
        e => new EmployeeHrDto(
            e.Id,
            e.FirstName,
            e.LastName,
            e.Email,
            e.EmploymentEndDate == null || e.EmploymentEndDate >= today,
            e.Team == null ? null : new EntityRef(e.Team.Id, e.Team.Name),
            e.Position == null ? null : new EntityRef(e.Position.Id, e.Position.Name),
            e.Manager == null ? null : new EntityRef(e.Manager.Id, e.Manager.FirstName + " " + e.Manager.LastName),
            e.HireDate,
            e.EmploymentEndDate);
}
