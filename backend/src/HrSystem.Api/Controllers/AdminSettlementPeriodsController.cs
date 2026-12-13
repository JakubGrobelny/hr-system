using HrSystem.Api.Security;
using HrSystem.Application.SettlementPeriods;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrSystem.Api.Controllers;

/// <summary>Settlement periods (calendar months): their working time norms, and closing them.</summary>
[ApiController]
[Route("api/admin/settlement-periods")]
[Authorize(Policy = Policies.Admin)]
public sealed class AdminSettlementPeriodsController(SettlementPeriodService periods) : ControllerBase
{
    /// <summary>The twelve months of the year.</summary>
    [HttpGet("{year:int}")]
    [ProducesResponseType<IReadOnlyList<SettlementPeriodDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<IReadOnlyList<SettlementPeriodDto>> GetYear(int year, CancellationToken cancellationToken) =>
        periods.GetYearAsync(year, cancellationToken);

    /// <summary>Closes the month for good: its time entries and settled timesheets can no longer change.</summary>
    [HttpPost("{year:int}/{month:int}/close")]
    [ProducesResponseType<SettlementPeriodDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<SettlementPeriodDto> Close(int year, int month, CancellationToken cancellationToken) =>
        periods.CloseAsync(year, month, cancellationToken);
}
