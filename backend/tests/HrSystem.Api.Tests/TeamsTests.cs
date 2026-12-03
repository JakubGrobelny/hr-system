using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;

namespace HrSystem.Api.Tests;

public sealed class TeamsTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task GetAll_AsEmployee_ReturnsTeamsWithMemberCounts()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await hr.CreateTeamAsync();
        await hr.CreateEmployeeAsync(teamId: team.Id);

        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var teams = await employee.GetFromJsonAsync<Team[]>("/api/teams");

        Assert.NotNull(teams);
        Assert.Equal(1, teams.Single(t => t.Id == team.Id).MemberCount);
    }

    [Fact]
    public async Task Create_AsEmployee_Returns403()
    {
        var client = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var response = await client.PostAsJsonAsync("/api/teams", new { name = "Backend" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsHr_ReturnsCreatedTeam()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var name = $"  Frontend {Guid.NewGuid():N}  ";

        var response = await client.PostAsJsonAsync("/api/teams", new { name, description = "Aplikacje webowe" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var team = await response.ReadAsAsync<Team>();
        Assert.Equal(name.Trim(), team.Name);
        Assert.Equal("Aplikacje webowe", team.Description);
        Assert.Equal(0, team.MemberCount);
        Assert.Equal($"/api/teams/{team.Id}", response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task Create_WithNameDifferingOnlyInCase_Returns409()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await client.CreateTeamAsync();

        var response = await client.PostAsJsonAsync("/api/teams", new { name = team.Name.ToUpperInvariant() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithBlankName_Returns400()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);

        var response = await client.PostAsJsonAsync("/api/teams", new { name = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_ChangesNameAndDescription()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await client.CreateTeamAsync();
        var newName = $"Platforma {Guid.NewGuid():N}";

        var response = await client.PutAsJsonAsync($"/api/teams/{team.Id}", new { name = newName, description = "Infrastruktura" });

        var updated = await response.ReadAsAsync<Team>();
        Assert.Equal(newName, updated.Name);
        Assert.Equal("Infrastruktura", updated.Description);
    }

    [Fact]
    public async Task Delete_TeamWithMembers_Returns409()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await client.CreateTeamAsync();
        await client.CreateEmployeeAsync(teamId: team.Id);

        var response = await client.DeleteAsync($"/api/teams/{team.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_EmptyTeam_RemovesIt()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await client.CreateTeamAsync();

        var response = await client.DeleteAsync($"/api/teams/{team.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/teams/{team.Id}")).StatusCode);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
