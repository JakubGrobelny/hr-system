using HrSystem.Api.Security;
using HrSystem.Application.Projects;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>
/// Projects: visible to every signed-in user, created by managers. Changes are reserved for the
/// project's owner or an administrator (checked by <see cref="ProjectService"/>, 403 otherwise).
/// </summary>
[ApiController]
[Route("api/projects")]
public sealed class ProjectsController(ProjectService projects) : ControllerBase
{
    /// <summary>Lists projects, optionally filtered by status, client or the signed-in user's involvement.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProjectSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<ProjectSummaryDto>> Search([FromQuery] ProjectSearchQuery query, CancellationToken cancellationToken) =>
        projects.SearchAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<ProjectDto> GetById(Guid id, CancellationToken cancellationToken) =>
        projects.GetByIdAsync(id, cancellationToken);

    /// <summary>Creates a project; the signed-in manager becomes its owner.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.Manager)]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ProjectDto>> Create(CreateProjectRequest request, CancellationToken cancellationToken)
    {
        var project = await projects.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = project.Id }, project);
    }

    /// <summary>Changes the project's data or hands it over to another owner.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ProjectDto> Update(Guid id, UpdateProjectRequest request, CancellationToken cancellationToken) =>
        projects.UpdateAsync(id, request, cancellationToken);

    /// <summary>Closes, reopens, archives or restores the project.</summary>
    [HttpPut("{id:guid}/status")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ProjectDto> ChangeStatus(Guid id, ChangeProjectStatusRequest request, CancellationToken cancellationToken) =>
        projects.ChangeStatusAsync(id, request, cancellationToken);

    /// <summary>Assigns employees to the project; returns the project with its members.</summary>
    [HttpPost("{id:guid}/members")]
    [ProducesResponseType<ProjectDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ProjectDto> AddMembers(Guid id, AddProjectMembersRequest request, CancellationToken cancellationToken) =>
        projects.AddMembersAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}/members/{employeeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemoveMember(Guid id, Guid employeeId, CancellationToken cancellationToken)
    {
        await projects.RemoveMemberAsync(id, employeeId, cancellationToken);
        return NoContent();
    }
}
