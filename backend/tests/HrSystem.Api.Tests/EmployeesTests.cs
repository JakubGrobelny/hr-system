using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;

namespace HrSystem.Api.Tests;

public sealed class EmployeesTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task GetMe_ReturnsProfileOfSignedInEmployee()
    {
        var client = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var employee = await client.GetFromJsonAsync<Employee>("/api/employees/me");

        Assert.NotNull(employee);
        Assert.Equal(HrSystemApiFactory.EmployeeEmail, employee.Email);
        Assert.Equal("Jan", employee.FirstName);
        Assert.True(employee.IsActive);
        Assert.Equal("Piotr Nowak", employee.Manager?.Name);
    }

    [Fact]
    public async Task GetById_UnknownEmployee_Returns404ProblemDetails()
    {
        var client = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var response = await client.GetAsync($"/api/employees/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetById_WithoutSession_Returns401()
    {
        var response = await factory.CreateClient().GetAsync($"/api/employees/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("WIŚNIEWSKI")]
    [InlineData("jan wiś")]
    [InlineData("employee@")]
    public async Task Search_MatchesEveryWordInNameOrEmailIgnoringCase(string search)
    {
        var client = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var employees = await client.GetFromJsonAsync<Employee[]>($"/api/employees?search={Uri.EscapeDataString(search)}");

        Assert.Equal(HrSystemApiFactory.EmployeeEmail, Assert.Single(employees ?? []).Email);
    }

    [Fact]
    public async Task Search_ByManager_ReturnsDirectReports()
    {
        var client = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var me = await client.GetFromJsonAsync<Employee>("/api/employees/me");

        var reports = await client.GetFromJsonAsync<Employee[]>($"/api/employees?managerId={me!.Manager!.Id}");

        Assert.Contains(reports ?? [], e => e.Id == me.Id);
        Assert.All(reports ?? [], e => Assert.Equal(me.Manager.Id, e.Manager?.Id));
    }

    [Fact]
    public async Task Search_ByTeam_ReturnsOnlyTeamMembers()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await hr.CreateTeamAsync();
        var member = await hr.CreateEmployeeAsync(teamId: team.Id);
        await hr.CreateEmployeeAsync();

        var employees = await hr.GetFromJsonAsync<Employee[]>($"/api/employees?teamId={team.Id}");

        Assert.Equal(member.Id, Assert.Single(employees ?? []).Id);
    }

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
