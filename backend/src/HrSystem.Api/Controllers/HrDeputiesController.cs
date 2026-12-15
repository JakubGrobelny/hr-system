using HrSystem.Api.Security;
using HrSystem.Application.Approvals;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>All deputy assignments, for HR. HR assigns and revokes them through <see cref="DeputiesController"/>.</summary>
[ApiController]
[Route("api/hr/deputies")]
[Authorize(Policy = Policies.Hr)]
public sealed class HrDeputiesController(DeputyService deputies) : ControllerBase
{
    /// <summary>Current and upcoming assignments; with <paramref name="includePast"/> also ended and revoked ones.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DeputyAssignmentDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<DeputyAssignmentDto>> GetAll([FromQuery] bool includePast, CancellationToken cancellationToken) =>
        await deputies.GetAllAsync(includePast, cancellationToken);
}
