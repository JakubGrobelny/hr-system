using HrSystem.Application.Calendar;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>The company calendar: working days, public holidays and closed settlement periods.</summary>
[ApiController]
[Route("api/calendar")]
public sealed class CalendarController(CalendarService calendar) : ControllerBase
{
    [HttpGet("days")]
    [ProducesResponseType<IReadOnlyList<CalendarDayDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<CalendarDayDto>> GetDays([FromQuery] CalendarRangeQuery query, CancellationToken cancellationToken) =>
        calendar.GetDaysAsync(query, cancellationToken);
}
