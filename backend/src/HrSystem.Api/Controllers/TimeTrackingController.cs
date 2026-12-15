using HrSystem.Application.TimeTracking;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>
/// The signed-in employee's own working time: manual entries in the weekly timesheet and the
/// start/stop timer. Dates and times are in the company's time zone (Europe/Warsaw).
/// </summary>
[ApiController]
[Route("api/time-tracking")]
public sealed class TimeTrackingController(TimeEntryService entries, TimerService timer, MonthlyWorkTimeService months)
    : ControllerBase
{
    /// <summary>
    /// The signed-in employee's working time in a month: their norm (full-time norm times their working
    /// time fraction), the approved absences that lower it, and the time worked.
    /// </summary>
    [HttpGet("months/{year:int}/{month:int:range(1,12)}")]
    [ProducesResponseType<MonthlyWorkTimeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<MonthlyWorkTimeDto> GetMonth(int year, int month, CancellationToken cancellationToken) =>
        months.GetAsync(year, month, cancellationToken);

    /// <summary>Active projects the signed-in employee is a member of, i.e. can register time in.</summary>
    [HttpGet("projects")]
    [ProducesResponseType<IReadOnlyList<TimeTrackingProjectDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<TimeTrackingProjectDto>> GetProjects(CancellationToken cancellationToken) =>
        entries.GetProjectsAsync(cancellationToken);

    /// <summary>Entries whose business day falls in the given range (inclusive), ordered by start.</summary>
    [HttpGet("entries")]
    [ProducesResponseType<IReadOnlyList<TimeEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<TimeEntryDto>> GetEntries([FromQuery] TimeEntryRangeQuery query, CancellationToken cancellationToken) =>
        entries.GetEntriesAsync(query, cancellationToken);

    [HttpGet("entries/{id:guid}")]
    [ProducesResponseType<TimeEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<TimeEntryDto> GetEntry(Guid id, CancellationToken cancellationToken) =>
        entries.GetByIdAsync(id, cancellationToken);

    [HttpPost("entries")]
    [ProducesResponseType<TimeEntryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TimeEntryDto>> CreateEntry(SaveTimeEntryRequest request, CancellationToken cancellationToken)
    {
        var entry = await entries.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetEntry), new { id = entry.Id }, entry);
    }

    [HttpPut("entries/{id:guid}")]
    [ProducesResponseType<TimeEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TimeEntryDto> UpdateEntry(Guid id, SaveTimeEntryRequest request, CancellationToken cancellationToken) =>
        entries.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("entries/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteEntry(Guid id, CancellationToken cancellationToken)
    {
        await entries.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>The running timer; 204 when none is running.</summary>
    [HttpGet("timer")]
    [ProducesResponseType<TimeEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult<TimeEntryDto>> GetTimer(CancellationToken cancellationToken) =>
        await timer.GetAsync(cancellationToken) is { } running ? running : NoContent();

    /// <summary>Starts the timer; a timer that is already running is stopped first.</summary>
    [HttpPost("timer/start")]
    [ProducesResponseType<TimeEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TimeEntryDto> StartTimer(TimerRequest request, CancellationToken cancellationToken) =>
        timer.StartAsync(request, cancellationToken);

    /// <summary>Changes the project or description of the running timer.</summary>
    [HttpPut("timer")]
    [ProducesResponseType<TimeEntryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<TimeEntryDto> UpdateTimer(TimerRequest request, CancellationToken cancellationToken) =>
        timer.UpdateAsync(request, cancellationToken);

    /// <summary>Stops the timer; returns the resulting entries, one per business day.</summary>
    [HttpPost("timer/stop")]
    [ProducesResponseType<IReadOnlyList<TimeEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<IReadOnlyList<TimeEntryDto>> StopTimer(CancellationToken cancellationToken) =>
        timer.StopAsync(cancellationToken);
}
