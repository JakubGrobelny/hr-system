using HrSystem.Application.Absences;
using HrSystem.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>
/// Absence requests: the signed-in employee asks for days off and sees their leave; approvers (the
/// employee's manager, or HR for employees without one) approve or reject requests. Rights come from
/// the organization structure and are checked by <see cref="AbsenceRequestService"/>; requests the
/// user may not see are reported as not found.
/// </summary>
[ApiController]
[Route("api/absences")]
public sealed class AbsencesController(
    AbsenceRequestService absences, AbsenceCalendarService calendar, TimeProvider timeProvider) : ControllerBase
{
    /// <summary>The signed-in employee's requests starting in <paramref name="year"/> (default: this year).</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AbsenceRequestDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<IReadOnlyList<AbsenceRequestDto>> GetMine([FromQuery] int? year, CancellationToken cancellationToken) =>
        absences.GetMineAsync(year ?? timeProvider.GetBusinessToday().Year, cancellationToken);

    /// <summary>The signed-in employee's annual leave in <paramref name="year"/> (default: this year).</summary>
    [HttpGet("balance")]
    [ProducesResponseType<LeaveBalanceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<LeaveBalanceDto> GetBalance([FromQuery] int? year, CancellationToken cancellationToken) =>
        absences.GetMyBalanceAsync(year ?? timeProvider.GetBusinessToday().Year, cancellationToken);

    /// <summary>Submits a request; the approvers are notified.</summary>
    [HttpPost]
    [ProducesResponseType<AbsenceRequestDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AbsenceRequestDto>> Create(CreateAbsenceRequest request, CancellationToken cancellationToken)
    {
        var absence = await absences.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = absence.Id }, absence);
    }

    /// <summary>
    /// The absence calendar: absences of a team's employees, or of everyone's, in a range of at most a
    /// year. Approved ones are visible to everyone; pending requests and the types only to the
    /// employee, their approvers and HR.
    /// </summary>
    [HttpGet("calendar")]
    [ProducesResponseType<AbsenceCalendarDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<AbsenceCalendarDto> GetCalendar([FromQuery] AbsenceCalendarQuery query, CancellationToken cancellationToken) =>
        calendar.GetAsync(query, cancellationToken);

    /// <summary>Requests waiting for the signed-in user's decision.</summary>
    [HttpGet("pending")]
    [ProducesResponseType<IReadOnlyList<PendingAbsenceRequestDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<PendingAbsenceRequestDto>> GetPending(CancellationToken cancellationToken) =>
        absences.GetPendingAsync(cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AbsenceRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AbsenceRequestDto> GetById(Guid id, CancellationToken cancellationToken) =>
        absences.GetByIdAsync(id, cancellationToken);

    /// <summary>Withdraws the signed-in employee's request: a pending one, or an approved one before it starts.</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<AbsenceRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<AbsenceRequestDto> Cancel(Guid id, CancellationToken cancellationToken) =>
        absences.CancelAsync(id, cancellationToken);

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<AbsenceRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<AbsenceRequestDto> Approve(Guid id, CancellationToken cancellationToken) =>
        absences.ApproveAsync(id, cancellationToken);

    /// <summary>Rejects the request with a reason.</summary>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<AbsenceRequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<AbsenceRequestDto> Reject(Guid id, RejectAbsenceRequest request, CancellationToken cancellationToken) =>
        absences.RejectAsync(id, request, cancellationToken);
}
