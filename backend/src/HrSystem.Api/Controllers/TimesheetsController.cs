using HrSystem.Application.TimeTracking;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>
/// Weekly timesheets: the signed-in employee submits their weeks; approvers (the employee's
/// manager, or HR for employees without one) approve or reject them. Rights come from the
/// organization structure and are checked by <see cref="TimesheetService"/>; timesheets the user
/// may not see are reported as not found.
/// </summary>
[ApiController]
[Route("api/timesheets")]
public sealed class TimesheetsController(TimesheetService timesheets) : ControllerBase
{
    /// <summary>The signed-in employee's week, submitted or not. <paramref name="weekStart"/> is a Monday.</summary>
    [HttpGet("week/{weekStart}")]
    [ProducesResponseType<TimesheetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TimesheetDto> GetWeek(DateOnly weekStart, CancellationToken cancellationToken) =>
        timesheets.GetWeekAsync(weekStart, cancellationToken);

    /// <summary>Submits the week for approval (or again, after a rejection); its entries are locked.</summary>
    [HttpPost("week/{weekStart}/submit")]
    [ProducesResponseType<TimesheetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TimesheetDto> Submit(DateOnly weekStart, CancellationToken cancellationToken) =>
        timesheets.SubmitAsync(weekStart, cancellationToken);

    /// <summary>Timesheets waiting for the signed-in user's decision.</summary>
    [HttpGet("pending")]
    [ProducesResponseType<IReadOnlyList<TimesheetSummaryDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TimesheetSummaryDto>> GetPending(CancellationToken cancellationToken) =>
        timesheets.GetPendingAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TimesheetDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TimesheetDetailDto> GetById(Guid id, CancellationToken cancellationToken) =>
        timesheets.GetByIdAsync(id, cancellationToken);

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<TimesheetDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TimesheetDetailDto> Approve(Guid id, CancellationToken cancellationToken) =>
        timesheets.ApproveAsync(id, cancellationToken);

    /// <summary>Rejects the timesheet with a comment about the corrections needed; its entries are unlocked.</summary>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<TimesheetDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TimesheetDetailDto> Reject(Guid id, RejectTimesheetRequest request, CancellationToken cancellationToken) =>
        timesheets.RejectAsync(id, request, cancellationToken);
}
