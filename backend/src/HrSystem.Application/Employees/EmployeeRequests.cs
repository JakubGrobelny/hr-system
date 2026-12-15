using System.ComponentModel.DataAnnotations;
using HrSystem.Domain.Employees;

namespace HrSystem.Application.Employees;

/// <summary>Filters of the employee directory. Every given filter must match.</summary>
public sealed record EmployeeSearchQuery(
    [MaxLength(100)] string? Search = null,
    Guid? TeamId = null,
    Guid? PositionId = null,
    Guid? ManagerId = null,
    bool IncludeFormer = false);

/// <param name="PriorSeniorityMonths">Months of earlier work and education counted towards seniority (art. 155 KP).</param>
/// <param name="IsFirstJob">The employee's first job: leave accrues monthly in the year they were hired.</param>
/// <param name="WorkingTimeNumerator">The part of full time the employee works, e.g. 3 of 3/4; full time by default.</param>
/// <param name="WorkingTimeDenominator">The denominator of the fraction, e.g. 4 of 3/4.</param>
public sealed record CreateEmployeeRequest(
    [Required, MaxLength(Employee.NameMaxLength)] string FirstName,
    [Required, MaxLength(Employee.NameMaxLength)] string LastName,
    [Required, EmailAddress, MaxLength(Employee.EmailMaxLength)] string Email,
    [Required] DateOnly? HireDate,
    DateOnly? EmploymentEndDate,
    Guid? TeamId,
    Guid? PositionId,
    Guid? ManagerId,
    [Range(0, Employee.MaxPriorSeniorityMonths)] int PriorSeniorityMonths = 0,
    bool IsFirstJob = false,
    [Range(1, Employee.MaxWorkingTimeDenominator)] int WorkingTimeNumerator = 1,
    [Range(1, Employee.MaxWorkingTimeDenominator)] int WorkingTimeDenominator = 1);

/// <summary>The e-mail cannot be changed: it is also the login of the employee's user account.</summary>
/// <param name="PriorSeniorityMonths">Months of earlier work and education counted towards seniority (art. 155 KP).</param>
/// <param name="IsFirstJob">The employee's first job: leave accrues monthly in the year they were hired.</param>
/// <param name="WorkingTimeNumerator">The part of full time the employee works, e.g. 3 of 3/4; full time by default.</param>
/// <param name="WorkingTimeDenominator">The denominator of the fraction, e.g. 4 of 3/4.</param>
public sealed record UpdateEmployeeRequest(
    [Required, MaxLength(Employee.NameMaxLength)] string FirstName,
    [Required, MaxLength(Employee.NameMaxLength)] string LastName,
    [Required] DateOnly? HireDate,
    DateOnly? EmploymentEndDate,
    Guid? TeamId,
    Guid? PositionId,
    Guid? ManagerId,
    [Range(0, Employee.MaxPriorSeniorityMonths)] int PriorSeniorityMonths = 0,
    bool IsFirstJob = false,
    [Range(1, Employee.MaxWorkingTimeDenominator)] int WorkingTimeNumerator = 1,
    [Range(1, Employee.MaxWorkingTimeDenominator)] int WorkingTimeDenominator = 1);
