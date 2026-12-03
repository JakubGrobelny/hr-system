using HrSystem.Application.Employees;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>Employee directory and basic profiles, visible to every signed-in user.</summary>
[ApiController]
[Route("api/employees")]
public sealed class EmployeesController(EmployeeService employees) : ControllerBase
{
    /// <summary>Searches employees by name or e-mail and filters them by team, position or manager.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmployeeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<EmployeeDto>> Search([FromQuery] EmployeeSearchQuery query, CancellationToken cancellationToken) =>
        employees.SearchAsync(query, cancellationToken);

    /// <summary>Profile of the signed-in employee.</summary>
    [HttpGet("me")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    public Task<EmployeeDto> GetMe(CancellationToken cancellationToken) =>
        employees.GetCurrentAsync(cancellationToken);

    /// <summary>Basic profile of any employee.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<EmployeeDto> GetById(Guid id, CancellationToken cancellationToken) =>
        employees.GetByIdAsync(id, cancellationToken);
}
