using System.Linq.Expressions;
using HrSystem.Application.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Application.Employees;

/// <summary>
/// Basic employee profile, visible to every authenticated user: name, e-mail and place in the
/// organization. Employment data is HR-only (<see cref="EmployeeHrDto"/>).
/// </summary>
public sealed record EmployeeDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    EntityRef? Team,
    EntityRef? Position,
    EntityRef? Manager)
{
    public static Expression<Func<Employee, EmployeeDto>> Projection(DateOnly today) =>
        e => new EmployeeDto(
            e.Id,
            e.FirstName,
            e.LastName,
            e.Email,
            e.EmploymentEndDate == null || e.EmploymentEndDate >= today,
            e.Team == null ? null : new EntityRef(e.Team.Id, e.Team.Name),
            e.Position == null ? null : new EntityRef(e.Position.Id, e.Position.Name),
            e.Manager == null ? null : new EntityRef(e.Manager.Id, e.Manager.FirstName + " " + e.Manager.LastName));
}
