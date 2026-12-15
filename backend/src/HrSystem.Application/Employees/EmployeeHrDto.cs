using System.Linq.Expressions;
using HrSystem.Application.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Application.Employees;

/// <summary>
/// Employee record as managed by HR: the public profile plus the employment period and what the
/// annual leave depends on.
/// </summary>
/// <param name="PriorSeniorityMonths">Months of earlier work and education counted towards seniority.</param>
/// <param name="IsFirstJob">The employee's first job: leave accrues monthly in the year they were hired.</param>
/// <param name="WorkingTimeNumerator">The part of full time the employee works, e.g. 3 of 3/4.</param>
/// <param name="WorkingTimeDenominator">The denominator of the fraction, e.g. 4 of 3/4.</param>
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
    DateOnly? EmploymentEndDate,
    int PriorSeniorityMonths,
    bool IsFirstJob,
    int WorkingTimeNumerator,
    int WorkingTimeDenominator)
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
            e.EmploymentEndDate,
            e.PriorSeniorityMonths,
            e.IsFirstJob,
            e.WorkingTimeNumerator,
            e.WorkingTimeDenominator);
}
