using HrSystem.Domain.Common;

namespace HrSystem.Application.Common;

/// <summary>
/// The company works in Polish time: "today", weeks and settlement periods are computed in
/// Europe/Warsaw, whatever time zone the server runs in.
/// </summary>
public static class BusinessTime
{
    /// <summary>IANA id of the company's time zone; the database uses it too (e.g. <c>AT TIME ZONE</c>).</summary>
    public const string TimeZoneId = "Europe/Warsaw";

    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public static DateOnly GetBusinessToday(this TimeProvider timeProvider) =>
        ToBusinessDateTime(timeProvider.GetUtcNow()).Date;

    /// <summary>The company's local date and time of an instant.</summary>
    public static (DateOnly Date, TimeOnly Time) ToBusinessDateTime(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, TimeZone).DateTime;
        return (DateOnly.FromDateTime(local), TimeOnly.FromDateTime(local));
    }

    /// <summary>
    /// The instant at which the given local date and time occurs in the company's time zone. A time
    /// skipped when clocks go forward does not exist; a time repeated when they go back means its
    /// first occurrence.
    /// </summary>
    public static DateTimeOffset AtBusinessTime(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (TimeZone.IsInvalidTime(local))
        {
            throw new DomainException($"{local:yyyy-MM-dd HH:mm} does not exist in Polish time (clocks go forward).");
        }

        // The larger offset (summer time) gives the earlier of the two instants.
        var offset = TimeZone.IsAmbiguousTime(local)
            ? TimeZone.GetAmbiguousTimeOffsets(local).Max()
            : TimeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    /// <summary>Monday of the week the date falls in; weeks run Monday to Sunday.</summary>
    public static DateOnly StartOfWeek(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>The instant at which the given business day starts (local midnight).</summary>
    public static DateTimeOffset StartOfBusinessDay(DateOnly date) => AtBusinessTime(date, TimeOnly.MinValue);

    /// <summary>
    /// Splits the period [<paramref name="start"/>, <paramref name="end"/>) at local midnights, giving
    /// one part per business day it covers.
    /// </summary>
    public static IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> SplitByBusinessDay(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
        {
            throw new ArgumentException("The end must be later than the start.", nameof(end));
        }

        var parts = new List<(DateTimeOffset, DateTimeOffset)>();
        for (var partStart = start; ;)
        {
            var nextMidnight = StartOfBusinessDay(ToBusinessDateTime(partStart).Date.AddDays(1));
            if (end <= nextMidnight)
            {
                parts.Add((partStart, end));
                return parts;
            }

            parts.Add((partStart, nextMidnight));
            partStart = nextMidnight;
        }
    }
}
