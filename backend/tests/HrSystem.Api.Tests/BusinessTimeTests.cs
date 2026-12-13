using HrSystem.Application.Common;
using HrSystem.Domain.Common;

namespace HrSystem.Api.Tests;

/// <summary>Conversions between instants and the company's local time (Europe/Warsaw).</summary>
public sealed class BusinessTimeTests
{
    [Fact]
    public void AtBusinessTime_UsesWinterAndSummerOffsets()
    {
        Assert.Equal(DateTimeOffset.Parse("2026-12-07T08:00:00Z"), BusinessTime.AtBusinessTime(new DateOnly(2026, 12, 7), new TimeOnly(9, 0)));
        Assert.Equal(DateTimeOffset.Parse("2026-07-06T07:00:00Z"), BusinessTime.AtBusinessTime(new DateOnly(2026, 7, 6), new TimeOnly(9, 0)));
    }

    [Fact]
    public void AtBusinessTime_SkippedWhenClocksGoForward_IsRejected()
    {
        // On 28 March 2027 clocks go from 02:00 straight to 03:00.
        Assert.Throws<DomainException>(() => BusinessTime.AtBusinessTime(new DateOnly(2027, 3, 28), new TimeOnly(2, 30)));
    }

    [Fact]
    public void AtBusinessTime_RepeatedWhenClocksGoBack_MeansTheFirstOccurrence()
    {
        // On 25 October 2026 clocks go back from 03:00 to 02:00, so 02:30 happens twice.
        Assert.Equal(DateTimeOffset.Parse("2026-10-25T00:30:00Z"), BusinessTime.AtBusinessTime(new DateOnly(2026, 10, 25), new TimeOnly(2, 30)));
    }

    [Fact]
    public void ToBusinessDateTime_GivesTheLocalDate()
    {
        var (date, time) = BusinessTime.ToBusinessDateTime(DateTimeOffset.Parse("2026-03-14T23:30:00Z"));

        Assert.Equal(new DateOnly(2026, 3, 15), date);
        Assert.Equal(new TimeOnly(0, 30), time);
    }

    [Fact]
    public void SplitByBusinessDay_WithinOneDay_ReturnsThePeriod()
    {
        var start = DateTimeOffset.Parse("2026-12-07T08:00:00Z");
        var end = DateTimeOffset.Parse("2026-12-07T16:00:00Z");

        Assert.Equal([(start, end)], BusinessTime.SplitByBusinessDay(start, end));
    }

    [Fact]
    public void SplitByBusinessDay_AcrossMidnights_SplitsAtEachLocalMidnight()
    {
        var start = BusinessTime.AtBusinessTime(new DateOnly(2026, 12, 7), new TimeOnly(22, 0));
        var end = BusinessTime.AtBusinessTime(new DateOnly(2026, 12, 9), new TimeOnly(1, 0));
        var midnight8 = BusinessTime.StartOfBusinessDay(new DateOnly(2026, 12, 8));
        var midnight9 = BusinessTime.StartOfBusinessDay(new DateOnly(2026, 12, 9));

        Assert.Equal([(start, midnight8), (midnight8, midnight9), (midnight9, end)], BusinessTime.SplitByBusinessDay(start, end));
    }

    [Fact]
    public void SplitByBusinessDay_OverTheNightClocksGoBack_KeepsTheLongerDay()
    {
        var start = BusinessTime.AtBusinessTime(new DateOnly(2026, 10, 25), new TimeOnly(0, 0));
        var end = BusinessTime.AtBusinessTime(new DateOnly(2026, 10, 26), new TimeOnly(1, 0));

        var parts = BusinessTime.SplitByBusinessDay(start, end);

        Assert.Equal(2, parts.Count);
        Assert.Equal(TimeSpan.FromHours(25), parts[0].End - parts[0].Start);
    }
}
