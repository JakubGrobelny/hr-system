namespace HrSystem.Application.Common;

/// <summary>
/// The company works in Polish time: "today", weeks and settlement periods are computed in
/// Europe/Warsaw, whatever time zone the server runs in.
/// </summary>
public static class BusinessTime
{
    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static DateOnly GetBusinessToday(this TimeProvider timeProvider) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZone).DateTime);
}
