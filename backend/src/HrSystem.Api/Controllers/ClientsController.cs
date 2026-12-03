using HrSystem.Api.Security;
using HrSystem.Application.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>Clients of the company's projects: visible to every signed-in user, maintained by managers.</summary>
[ApiController]
[Route("api/clients")]
public sealed class ClientsController(ClientService clients) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ClientDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<ClientDto>> GetAll(CancellationToken cancellationToken) =>
        clients.GetAllAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ClientDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ClientDto> GetById(Guid id, CancellationToken cancellationToken) =>
        clients.GetByIdAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = Policies.Manager)]
    [ProducesResponseType<ClientDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClientDto>> Create(SaveClientRequest request, CancellationToken cancellationToken)
    {
        var client = await clients.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = client.Id }, client);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Manager)]
    [ProducesResponseType<ClientDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ClientDto> Update(Guid id, SaveClientRequest request, CancellationToken cancellationToken) =>
        clients.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a client that has no projects.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Manager)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await clients.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
