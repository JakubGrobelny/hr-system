using HrSystem.Api.Security;
using HrSystem.Application.Absences;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>Employees' leave as HR manages it: the balance of a year, the requests, and corrections.</summary>
[ApiController]
[Route("api/hr/employees/{employeeId:guid}/leave/{year:int}")]
[Authorize(Policy = Policies.Hr)]
public sealed class HrLeaveController(LeaveAdministrationService leave) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<EmployeeLeaveDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<EmployeeLeaveDto> Get(Guid employeeId, int year, CancellationToken cancellationToken) =>
        leave.GetAsync(employeeId, year, cancellationToken);

    /// <summary>Adds a correction, e.g. leave carried over from the previous year (positive days) or taken elsewhere (negative).</summary>
    [HttpPost("adjustments")]
    [ProducesResponseType<EmployeeLeaveDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<EmployeeLeaveDto> AddAdjustment(
        Guid employeeId, int year, CreateLeaveAdjustmentRequest request, CancellationToken cancellationToken) =>
        leave.AddAdjustmentAsync(employeeId, year, request, cancellationToken);
}
