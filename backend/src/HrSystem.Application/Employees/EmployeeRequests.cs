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

public sealed record CreateEmployeeRequest(
    [Required, MaxLength(Employee.NameMaxLength)] string FirstName,
    [Required, MaxLength(Employee.NameMaxLength)] string LastName,
    [Required, EmailAddress, MaxLength(Employee.EmailMaxLength)] string Email,
    [Required] DateOnly? HireDate,
    DateOnly? EmploymentEndDate,
    Guid? TeamId,
    Guid? PositionId,
    Guid? ManagerId);

/// <summary>The e-mail cannot be changed: it is also the login of the employee's user account.</summary>
public sealed record UpdateEmployeeRequest(
    [Required, MaxLength(Employee.NameMaxLength)] string FirstName,
    [Required, MaxLength(Employee.NameMaxLength)] string LastName,
    [Required] DateOnly? HireDate,
    DateOnly? EmploymentEndDate,
    Guid? TeamId,
    Guid? PositionId,
    Guid? ManagerId);
