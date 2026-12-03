using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;

namespace HrSystem.Api.Tests;

public sealed class PositionsTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task CreateRenameAndDelete_AsHr_Succeeds()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);

        var position = await client.CreatePositionAsync();
        var renamed = await (await client.PutAsJsonAsync($"/api/positions/{position.Id}", new { name = $"Tester {Guid.NewGuid():N}" }))
            .ReadAsAsync<Position>();
        var delete = await client.DeleteAsync($"/api/positions/{position.Id}");

        Assert.StartsWith("Tester", renamed.Name);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Fact]
    public async Task GetAll_AsEmployee_ReturnsEmployeeCounts()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var position = await hr.CreatePositionAsync();
        await hr.CreateEmployeeAsync(positionId: position.Id);
        await hr.CreateEmployeeAsync(positionId: position.Id);

        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var positions = await employee.GetFromJsonAsync<Position[]>("/api/positions");

        Assert.NotNull(positions);
        Assert.Equal(2, positions.Single(p => p.Id == position.Id).EmployeeCount);
    }

    [Fact]
    public async Task Create_AsManager_Returns403()
    {
        var client = await SignInAsync(HrSystemApiFactory.ManagerEmail);

        var response = await client.PostAsJsonAsync("/api/positions", new { name = "Architekt" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Rename_ToNameOfAnotherPosition_Returns409()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var first = await client.CreatePositionAsync();
        var second = await client.CreatePositionAsync();

        var response = await client.PutAsJsonAsync($"/api/positions/{second.Id}", new { name = first.Name.ToLowerInvariant() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_PositionHeldByEmployee_Returns409()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var position = await client.CreatePositionAsync();
        await client.CreateEmployeeAsync(positionId: position.Id);

        var response = await client.DeleteAsync($"/api/positions/{position.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
