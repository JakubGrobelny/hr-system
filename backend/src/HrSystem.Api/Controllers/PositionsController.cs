using HrSystem.Api.Security;
using HrSystem.Application.Organization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>Job positions: visible to every signed-in user, managed by HR.</summary>
[ApiController]
[Route("api/positions")]
public sealed class PositionsController(PositionService positions) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PositionDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PositionDto>> GetAll(CancellationToken cancellationToken) =>
        positions.GetAllAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PositionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PositionDto> GetById(Guid id, CancellationToken cancellationToken) =>
        positions.GetByIdAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Policies.Hr)]
    [ProducesResponseType<PositionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PositionDto>> Create(SavePositionRequest request, CancellationToken cancellationToken)
    {
        var position = await positions.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = position.Id }, position);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Hr)]
    [ProducesResponseType<PositionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<PositionDto> Update(Guid id, SavePositionRequest request, CancellationToken cancellationToken) =>
        positions.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a position that no employee holds.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Hr)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await positions.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
