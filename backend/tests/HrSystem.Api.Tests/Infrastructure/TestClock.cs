namespace HrSystem.Api.Tests.Infrastructure;

/// <summary>
/// The API's clock in tests. It shows the real time until a test moves it; from then on it stands
/// still until moved again. It only moves forward: sign-in cookies and data protection keys
/// issued at the current time stay valid.
/// Moves of more than a few hours outdate the sign-in cookie (8 hours), so tests sign in after
/// moving the clock to a different day.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    private readonly Lock _lock = new();
    private DateTimeOffset? _now;

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return _now ?? base.GetUtcNow();
        }
    }

    public void Advance(TimeSpan duration)
    {
        Assert.True(duration >= TimeSpan.Zero, "The test clock only moves forward.");
        lock (_lock)
        {
            _now = (_now ?? base.GetUtcNow()) + duration;
        }
    }

    /// <summary>
    /// Moves the clock to the next moment that is <paramref name="time"/> in Warsaw (at least an
    /// hour ahead, so that the previous test's entries are in the past), at a whole minute.
    /// </summary>
    public DateTimeOffset AdvanceTo(TimeOnly time)
    {
        var earliest = GetUtcNow().AddHours(1);
        var localEarliest = TimeZoneInfo.ConvertTime(earliest, Warsaw).DateTime;
        var date = DateOnly.FromDateTime(localEarliest);
        if (TimeOnly.FromDateTime(localEarliest) > time)
        {
            date = date.AddDays(1);
        }

        var local = date.ToDateTime(time);
        var target = new DateTimeOffset(local, Warsaw.GetUtcOffset(local)).ToUniversalTime();
        Advance(target - GetUtcNow());
        return target;
    }
}
