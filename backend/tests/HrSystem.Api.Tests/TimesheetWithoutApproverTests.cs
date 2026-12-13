using System.Net;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common;

namespace HrSystem.Api.Tests;

/// <summary>
/// A timesheet nobody could approve. Separate from <see cref="TimesheetsTests"/>, whose tests create
/// HR users: here the seeded HR employee, who has no manager, is the only one.
/// </summary>
public sealed class TimesheetWithoutApproverTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task Submit_WhenNobodyCouldApprove_Returns422()
    {
        var hr = factory.CreateClient();
        await hr.LoginAsAsync(HrSystemApiFactory.HrEmail);
        var lastWeek = BusinessTime.StartOfWeek(factory.Clock.GetBusinessToday()).AddDays(-7);

        var response = await hr.SubmitTimesheetAsync(lastWeek);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Null((await hr.GetTimesheetWeekAsync(lastWeek)).Status);
    }
}
