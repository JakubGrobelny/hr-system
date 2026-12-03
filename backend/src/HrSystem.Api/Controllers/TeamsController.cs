using HrSystem.Api.Security;
using HrSystem.Application.Organization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>Teams: visible to every signed-in user, managed by HR.</summary>
[ApiController]
[Route("api/teams")]
public sealed class TeamsController(TeamService teams) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TeamDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TeamDto>> GetAll(CancellationToken cancellationToken) =>
        teams.GetAllAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TeamDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TeamDto> GetById(Guid id, CancellationToken cancellationToken) =>
        teams.GetByIdAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Policies.Hr)]
    [ProducesResponseType<TeamDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TeamDto>> Create(SaveTeamRequest request, CancellationToken cancellationToken)
    {
        var team = await teams.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = team.Id }, team);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Hr)]
    [ProducesResponseType<TeamDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<TeamDto> Update(Guid id, SaveTeamRequest request, CancellationToken cancellationToken) =>
        teams.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a team that no employee is assigned to.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Hr)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await teams.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
