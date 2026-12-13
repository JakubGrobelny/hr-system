using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common.Security;

namespace HrSystem.Api.Tests;

/// <summary>
/// Time entries and the timer. Every test works with a new employee, so their entries never
/// overlap with other tests' entries. Timer tests move the API's clock and sign in afterwards.
/// </summary>
public sealed class TimeTrackingTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    private static readonly DateOnly Monday = new(2026, 12, 7);

    [Fact]
    public async Task GetProjects_ListsOnlyActiveProjectsTheEmployeeIsAssignedTo()
    {
        var (employee, project, manager) = await ArrangeAsync();
        var closed = await manager.CreateProjectAsync();
        await manager.AddProjectMembersAsync(closed.Id, (await employee.GetCurrentUserAsync()).EmployeeId);
        await manager.ChangeProjectStatusAsync(closed.Id, "Closed");
        await manager.CreateProjectAsync();

        var projects = await employee.GetFromJsonAsync<TimeTrackingProject[]>("/api/time-tracking/projects");

        Assert.Equal(project.Id, Assert.Single(projects!).Id);
    }

    [Fact]
    public async Task CreateEntry_ReturnsLocalTimesAndDuration()
    {
        var (employee, project, _) = await ArrangeAsync();

        var response = await employee.PostTimeEntryAsync(project.Id, Monday, new TimeOnly(9, 0), new TimeOnly(12, 30), "Przegląd kodu");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var entry = await response.ReadAsAsync<TimeEntry>();
        Assert.Equal(project.Id, entry.Project.Id);
        Assert.Equal(project.Client.Id, entry.Client.Id);
        Assert.Equal("Przegląd kodu", entry.Description);
        Assert.Equal(Monday, entry.Date);
        Assert.Equal(new TimeOnly(9, 0), entry.StartTime);
        Assert.Equal(new TimeOnly(12, 30), entry.EndTime);
        Assert.Equal(DateTimeOffset.Parse("2026-12-07T08:00:00Z"), entry.StartedAt);
        Assert.Equal(12_600, entry.DurationSeconds);
        Assert.False(entry.IsRunning);
        Assert.True(entry.IsEditable);
    }

    [Fact]
    public async Task CreateEntry_OnTheDayClocksGoBack_CountsTheRepeatedHour()
    {
        var (employee, project, _) = await ArrangeAsync();

        var entry = await employee.CreateTimeEntryAsync(project.Id, new DateOnly(2026, 10, 25), new TimeOnly(1, 0), new TimeOnly(4, 0));

        Assert.Equal(4 * 3600, entry.DurationSeconds);
    }

    [Fact]
    public async Task CreateEntry_AtATimeSkippedByClocksGoingForward_Returns422()
    {
        var (employee, project, _) = await ArrangeAsync();

        var response = await employee.PostTimeEntryAsync(project.Id, new DateOnly(2027, 3, 28), new TimeOnly(2, 30), new TimeOnly(4, 0));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task CreateEntry_EndingAtMidnight_BelongsToItsDay()
    {
        var (employee, project, _) = await ArrangeAsync();

        var entry = await employee.CreateTimeEntryAsync(project.Id, Monday, new TimeOnly(22, 0), TimeOnly.MinValue);

        Assert.Equal(Monday, entry.Date);
        Assert.Equal(TimeOnly.MinValue, entry.EndTime);
        Assert.Equal(2 * 3600, entry.DurationSeconds);
    }

    [Fact]
    public async Task CreateEntry_EndingBeforeItStarts_Returns422()
    {
        var (employee, project, _) = await ArrangeAsync();

        var response = await employee.PostTimeEntryAsync(project.Id, Monday, new TimeOnly(12, 0), new TimeOnly(9, 0));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task CreateEntry_OverlappingAnotherEntry_Returns409_ButAnAdjacentOneIsAccepted()
    {
        var (employee, project, _) = await ArrangeAsync();
        await employee.CreateTimeEntryAsync(project.Id, Monday, new TimeOnly(9, 0), new TimeOnly(12, 0));

        var overlapping = await employee.PostTimeEntryAsync(project.Id, Monday, new TimeOnly(11, 0), new TimeOnly(13, 0));
        var adjacent = await employee.PostTimeEntryAsync(project.Id, Monday, new TimeOnly(12, 0), new TimeOnly(13, 0));

        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
        Assert.Equal(HttpStatusCode.Created, adjacent.StatusCode);
    }

    [Fact]
    public async Task CreateEntry_InProjectTheEmployeeIsNotAssignedTo_Returns422()
    {
        var (employee, _, manager) = await ArrangeAsync();
        var otherProject = await manager.CreateProjectAsync();

        var response = await employee.PostTimeEntryAsync(otherProject.Id, Monday, new TimeOnly(9, 0), new TimeOnly(10, 0));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task ClosedProject_AcceptsNoNewEntries_ButExistingOnesStayEditable()
    {
        var (employee, project, manager) = await ArrangeAsync();
        var entry = await employee.CreateTimeEntryAsync(project.Id, Monday, new TimeOnly(9, 0), new TimeOnly(10, 0));
        await manager.ChangeProjectStatusAsync(project.Id, "Closed");

        var newEntry = await employee.PostTimeEntryAsync(project.Id, Monday, new TimeOnly(10, 0), new TimeOnly(11, 0));
        var update = await employee.PutAsJsonAsync($"/api/time-tracking/entries/{entry.Id}", new
        {
            projectId = project.Id,
            description = "Poprawiony opis",
            date = Monday,
            startTime = new TimeOnly(9, 0),
            endTime = new TimeOnly(10, 30),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, newEntry.StatusCode);
        var updated = await update.ReadAsAsync<TimeEntry>();
        Assert.Equal("Poprawiony opis", updated.Description);
        Assert.Equal(5400, updated.DurationSeconds);
    }

    [Fact]
    public async Task ArchivedProject_EntriesAreReadOnly()
    {
        var (employee, project, manager) = await ArrangeAsync();
        var entry = await employee.CreateTimeEntryAsync(project.Id, Monday, new TimeOnly(9, 0), new TimeOnly(10, 0));
        await manager.ChangeProjectStatusAsync(project.Id, "Archived");

        var update = await employee.PutAsJsonAsync($"/api/time-tracking/entries/{entry.Id}", new
        {
            projectId = project.Id,
            description = "Zmiana",
            date = Monday,
            startTime = new TimeOnly(9, 0),
            endTime = new TimeOnly(10, 0),
        });
        var delete = await employee.DeleteAsync($"/api/time-tracking/entries/{entry.Id}");
        var stored = await employee.GetFromJsonAsync<TimeEntry>($"/api/time-tracking/entries/{entry.Id}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, update.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delete.StatusCode);
        Assert.False(stored!.IsEditable);
    }

    [Fact]
    public async Task GetEntries_ReturnsOwnEntriesOfTheRangeInOrder()
    {
        var (employee, project, _) = await ArrangeAsync();
        var (colleague, colleagueProject, _) = await ArrangeAsync();
        var sunday = Monday.AddDays(6);
        await employee.CreateTimeEntryAsync(project.Id, Monday.AddDays(-1), new TimeOnly(9, 0), new TimeOnly(10, 0));
        var late = await employee.CreateTimeEntryAsync(project.Id, sunday, new TimeOnly(9, 0), new TimeOnly(10, 0));
        var early = await employee.CreateTimeEntryAsync(project.Id, Monday, new TimeOnly(9, 0), new TimeOnly(10, 0));
        await employee.CreateTimeEntryAsync(project.Id, sunday.AddDays(1), new TimeOnly(9, 0), new TimeOnly(10, 0));
        await colleague.CreateTimeEntryAsync(colleagueProject.Id, Monday, new TimeOnly(9, 0), new TimeOnly(10, 0));

        var entries = await employee.GetFromJsonAsync<TimeEntry[]>(
            $"/api/time-tracking/entries?from={Monday:yyyy-MM-dd}&to={sunday:yyyy-MM-dd}");

        Assert.Equal([early.Id, late.Id], entries!.Select(e => e.Id));
    }

    [Fact]
    public async Task GetEntries_ForTooLongARange_Returns400()
    {
        var (employee, _, _) = await ArrangeAsync();

        var response = await employee.GetAsync("/api/time-tracking/entries?from=2026-01-01&to=2026-12-31");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EntriesOfAnotherEmployee_AreNotFound()
    {
        var (employee, project, _) = await ArrangeAsync();
        var (colleague, _, _) = await ArrangeAsync();
        var entry = await employee.CreateTimeEntryAsync(project.Id, Monday, new TimeOnly(9, 0), new TimeOnly(10, 0));

        var get = await colleague.GetAsync($"/api/time-tracking/entries/{entry.Id}");
        var delete = await colleague.DeleteAsync($"/api/time-tracking/entries/{entry.Id}");

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task DeleteEntry_RemovesIt()
    {
        var (employee, project, _) = await ArrangeAsync();
        var entry = await employee.CreateTimeEntryAsync(project.Id, Monday, new TimeOnly(9, 0), new TimeOnly(10, 0));

        var response = await employee.DeleteAsync($"/api/time-tracking/entries/{entry.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await employee.GetAsync($"/api/time-tracking/entries/{entry.Id}")).StatusCode);
    }

    [Fact]
    public async Task Timer_StartAndStop_RecordsTheElapsedTime()
    {
        factory.Clock.AdvanceTo(new TimeOnly(10, 0));
        var (employee, project, _) = await ArrangeAsync();

        var started = await (await employee.StartTimerAsync(project.Id, "Analiza")).ReadAsAsync<TimeEntry>();
        var running = await employee.GetFromJsonAsync<TimeEntry>("/api/time-tracking/timer");
        factory.Clock.Advance(TimeSpan.FromMinutes(90));
        var stopped = await (await employee.PostAsync("/api/time-tracking/timer/stop", content: null)).ReadAsAsync<TimeEntry[]>();

        Assert.True(started.IsRunning);
        Assert.Equal(new TimeOnly(10, 0), started.StartTime);
        Assert.Null(started.EndTime);
        Assert.Equal(started.Id, running!.Id);
        var entry = Assert.Single(stopped);
        Assert.Equal(started.Id, entry.Id);
        Assert.Equal("Analiza", entry.Description);
        Assert.Equal(new TimeOnly(11, 30), entry.EndTime);
        Assert.Equal(5400, entry.DurationSeconds);
        Assert.Equal(HttpStatusCode.NoContent, (await employee.GetAsync("/api/time-tracking/timer")).StatusCode);
    }

    [Fact]
    public async Task Timer_StoppedAfterMidnight_IsSplitIntoOneEntryPerDay()
    {
        var start = factory.Clock.AdvanceTo(new TimeOnly(23, 0));
        var (employee, project, _) = await ArrangeAsync();
        await employee.StartTimerAsync(project.Id);
        factory.Clock.Advance(TimeSpan.FromHours(2));

        var entries = await (await employee.PostAsync("/api/time-tracking/timer/stop", content: null)).ReadAsAsync<TimeEntry[]>();

        Assert.Equal(2, entries.Length);
        var firstDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(start, TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw")).DateTime);
        Assert.Equal((firstDay, new TimeOnly(23, 0), TimeOnly.MinValue), (entries[0].Date, entries[0].StartTime, entries[0].EndTime!.Value));
        Assert.Equal((firstDay.AddDays(1), TimeOnly.MinValue, new TimeOnly(1, 0)), (entries[1].Date, entries[1].StartTime, entries[1].EndTime!.Value));
        Assert.All(entries, e => Assert.Equal(3600, e.DurationSeconds));
    }

    [Fact]
    public async Task Timer_StartedWhileRunning_StopsThePreviousOne()
    {
        factory.Clock.AdvanceTo(new TimeOnly(9, 0));
        var (employee, project, _) = await ArrangeAsync();
        var first = await (await employee.StartTimerAsync(project.Id, "Spotkanie")).ReadAsAsync<TimeEntry>();
        factory.Clock.Advance(TimeSpan.FromMinutes(30));

        var second = await (await employee.StartTimerAsync(project.Id, "Programowanie")).ReadAsAsync<TimeEntry>();
        var stoppedFirst = await employee.GetFromJsonAsync<TimeEntry>($"/api/time-tracking/entries/{first.Id}");

        Assert.Equal(new TimeOnly(9, 30), second.StartTime);
        Assert.True(second.IsRunning);
        Assert.Equal(new TimeOnly(9, 30), stoppedFirst!.EndTime);
    }

    [Fact]
    public async Task Timer_Update_ChangesTheDescription()
    {
        factory.Clock.AdvanceTo(new TimeOnly(13, 0));
        var (employee, project, _) = await ArrangeAsync();
        await employee.StartTimerAsync(project.Id, "Spotkanie");

        var response = await employee.PutAsJsonAsync("/api/time-tracking/timer", new { projectId = project.Id, description = "Warsztaty" });

        Assert.Equal("Warsztaty", (await response.ReadAsAsync<TimeEntry>()).Description);
    }

    [Fact]
    public async Task Timer_Stop_WhenNoneIsRunning_Returns409()
    {
        var (employee, _, _) = await ArrangeAsync();

        var response = await employee.PostAsync("/api/time-tracking/timer/stop", content: null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Timer_InProjectTheEmployeeIsNotAssignedTo_Returns422()
    {
        var (employee, _, manager) = await ArrangeAsync();
        var otherProject = await manager.CreateProjectAsync();

        var response = await employee.StartTimerAsync(otherProject.Id);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task CreateEntry_OverlappingTheRunningTimer_Returns409()
    {
        var now = factory.Clock.AdvanceTo(new TimeOnly(8, 0));
        var (employee, project, _) = await ArrangeAsync();
        await employee.StartTimerAsync(project.Id);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw")).DateTime);

        var response = await employee.PostTimeEntryAsync(project.Id, today, new TimeOnly(10, 0), new TimeOnly(11, 0));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    /// <summary>A new employee, signed in, assigned to a new active project owned by the demo manager.</summary>
    private async Task<(HttpClient Employee, Project Project, HttpClient Manager)> ArrangeAsync()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var employee = await SignInAsync(await factory.CreateUserAsync(Roles.Employee));
        var project = await manager.CreateProjectAsync();
        await manager.AddProjectMembersAsync(project.Id, (await employee.GetCurrentUserAsync()).EmployeeId);
        return (employee, project, manager);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
