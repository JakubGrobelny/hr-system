using HrSystem.Api.Security;
using HrSystem.Application.Employees;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>Employee records managed by HR, including employment data hidden from other users.</summary>
[ApiController]
[Route("api/hr/employees")]
[Authorize(Policy = Policies.Hr)]
public sealed class HrEmployeesController(EmployeeAdministrationService employees) : ControllerBase
{
    /// <summary>All employees, including former ones.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmployeeHrDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<EmployeeHrDto>> GetAll(CancellationToken cancellationToken) =>
        employees.GetAllAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeHrDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<EmployeeHrDto> GetById(Guid id, CancellationToken cancellationToken) =>
        employees.GetByIdAsync(id, cancellationToken);

    /// <summary>Creates an employee profile (without a user account).</summary>
    [HttpPost]
    [ProducesResponseType<EmployeeHrDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<EmployeeHrDto>> Create(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var employee = await employees.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = employee.Id }, employee);
    }

    /// <summary>Updates the name, employment period, team, position and manager.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<EmployeeHrDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<EmployeeHrDto> Update(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken) =>
        employees.UpdateAsync(id, request, cancellationToken);
}
