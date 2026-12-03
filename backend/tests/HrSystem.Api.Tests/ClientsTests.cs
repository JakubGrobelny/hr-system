using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;

namespace HrSystem.Api.Tests;

public sealed class ClientsTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task Create_AsEmployee_Returns403()
    {
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var response = await employee.PostAsJsonAsync("/api/clients", new { name = "Bank" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsManager_IsVisibleToEveryone()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var created = await manager.CreateCustomerAsync();
        await manager.CreateProjectAsync(created.Id);

        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var clients = await employee.GetFromJsonAsync<Client[]>("/api/clients");

        Assert.Equal(1, clients!.Single(c => c.Id == created.Id).ProjectCount);
    }

    [Fact]
    public async Task Create_WithNameDifferingOnlyInCase_Returns409()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var client = await manager.CreateCustomerAsync();

        var response = await manager.PostAsJsonAsync("/api/clients", new { name = client.Name.ToUpperInvariant() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Update_RenamesClient()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var client = await manager.CreateCustomerAsync();
        var newName = $"Bank {Guid.NewGuid():N}";

        var response = await manager.PutAsJsonAsync($"/api/clients/{client.Id}", new { name = newName });

        Assert.Equal(newName, (await response.ReadAsAsync<Client>()).Name);
    }

    [Fact]
    public async Task Delete_ClientWithProjects_Returns409()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await manager.CreateProjectAsync();

        var response = await manager.DeleteAsync($"/api/clients/{project.Client.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_ClientWithoutProjects_RemovesIt()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var client = await manager.CreateCustomerAsync();

        var response = await manager.DeleteAsync($"/api/clients/{client.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync($"/api/clients/{client.Id}")).StatusCode);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
