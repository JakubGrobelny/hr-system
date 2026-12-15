using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Abstractions;
using HrSystem.LaborLaw;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Calendar;

/// <param name="IsWorkingDay">Monday to Friday and not a public holiday.</param>
/// <param name="Holiday">The name of the public holiday on the day.</param>
/// <param name="IsPeriodClosed">The day's settlement period is closed: its time entries cannot change.</param>
public sealed record CalendarDayDto(DateOnly Date, bool IsWorkingDay, string? Holiday, bool IsPeriodClosed);

/// <summary>Days from <see cref="From"/> to <see cref="To"/>, inclusive.</summary>
public sealed record CalendarRangeQuery([Required] DateOnly? From, [Required] DateOnly? To) : IValidatableObject
{
    public const int MaxDays = 366;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => ValidateRange(From, To);

    /// <summary>The rules of a range of calendar days, for every query that has one.</summary>
    public static IEnumerable<ValidationResult> ValidateRange(DateOnly? from, DateOnly? to)
    {
        if (from is { } start && to is { } end && (end < start || end.DayNumber - start.DayNumber >= MaxDays))
        {
            yield return new ValidationResult(
                $"The range has to end on or after its start and cover at most {MaxDays} days.", [nameof(To)]);
        }

        if (from?.Year < PolishCalendar.MinYear)
        {
            yield return new ValidationResult($"The calendar starts in {PolishCalendar.MinYear}.", [nameof(From)]);
        }
    }
}

/// <summary>The company calendar: public holidays (from <see cref="PolishCalendar"/>) and closed settlement periods.</summary>
public sealed class CalendarService(IAppDbContext db)
{
    public async Task<IReadOnlyList<CalendarDayDto>> GetDaysAsync(CalendarRangeQuery query, CancellationToken cancellationToken)
    {
        var (from, to) = (query.From!.Value, query.To!.Value);
        var holidays = PolishCalendar.PublicHolidays(from, to).ToDictionary(h => h.Date, h => h.Name);
        var closedPeriods = await db.ClosedPeriods
            .Where(p => p.StartDate <= to && p.EndDate >= from)
            .Select(p => new { p.StartDate, p.EndDate })
            .ToListAsync(cancellationToken);

        return Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(from.AddDays)
            .Select(day => new CalendarDayDto(
                day,
                day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.ContainsKey(day),
                holidays.GetValueOrDefault(day),
                closedPeriods.Any(p => p.StartDate <= day && day <= p.EndDate)))
            .ToList();
    }
}
