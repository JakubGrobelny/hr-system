using HrSystem.Application.Approvals;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>What waits for the signed-in user's decision (the approvals page and its menu badge).</summary>
[ApiController]
[Route("api/approvals")]
public sealed class ApprovalsController(ApprovalService approvals) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<ApprovalSummaryDto>(StatusCodes.Status200OK)]
    public Task<ApprovalSummaryDto> GetSummary(CancellationToken cancellationToken) =>
        approvals.GetSummaryAsync(cancellationToken);
}
