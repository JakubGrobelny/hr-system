using HrSystem.Application.Approvals;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>
/// Deputy assignments: a manager names a deputy who decides on their direct reports' timesheets and
/// absence requests for a period. Managers assign their own deputies, HR anyone's; the rights are
/// checked by <see cref="DeputyService"/>.
/// </summary>
[ApiController]
[Route("api/deputies")]
public sealed class DeputiesController(DeputyService deputies) : ControllerBase
{
    /// <summary>The signed-in user's deputies and the people they stand in for, current and upcoming.</summary>
    [HttpGet]
    [ProducesResponseType<MyDeputiesDto>(StatusCodes.Status200OK)]
    public Task<MyDeputiesDto> GetMine(CancellationToken cancellationToken) => deputies.GetMineAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<DeputyAssignmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<DeputyAssignmentDto> GetById(Guid id, CancellationToken cancellationToken) =>
        deputies.GetByIdAsync(id, cancellationToken);

    /// <summary>Assigns a deputy to the signed-in user or, for HR, to anyone; the deputy is notified.</summary>
    [HttpPost]
    [ProducesResponseType<DeputyAssignmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<DeputyAssignmentDto>> Create(
        CreateDeputyAssignmentRequest request, CancellationToken cancellationToken)
    {
        var assignment = await deputies.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = assignment.Id }, assignment);
    }

    /// <summary>Ends an active assignment now or cancels an upcoming one; the deputy is notified.</summary>
    [HttpPost("{id:guid}/revoke")]
    [ProducesResponseType<DeputyAssignmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<DeputyAssignmentDto> Revoke(Guid id, CancellationToken cancellationToken) =>
        deputies.RevokeAsync(id, cancellationToken);
}
