using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;

namespace HrSystem.Api.Tests;

public sealed class HrEmployeesTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task GetAll_AsEmployee_Returns403()
    {
        var client = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var response = await client.GetAsync("/api/hr/employees");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_AsHr_ReturnsEmploymentData()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);

        var employees = await client.GetFromJsonAsync<EmployeeRecord[]>("/api/hr/employees");

        Assert.NotNull(employees);
        var jan = employees.Single(e => e.Email == HrSystemApiFactory.EmployeeEmail);
        Assert.Equal(new DateOnly(2023, 2, 1), jan.HireDate);
        Assert.Null(jan.EmploymentEndDate);
        Assert.Equal("Piotr Nowak", jan.Manager?.Name);
    }

    [Fact]
    public async Task Create_WithTeamPositionAndManager_MakesProfileVisibleToEveryone()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var team = await hr.CreateTeamAsync();
        var position = await hr.CreatePositionAsync();
        var manager = await hr.CreateEmployeeAsync();

        var response = await hr.PostAsJsonAsync("/api/hr/employees", new
        {
            firstName = " Zofia ",
            lastName = "Lewandowska",
            email = $"Zofia.{Guid.NewGuid():N}@HR.local",
            hireDate = new DateOnly(2025, 10, 1),
            teamId = team.Id,
            positionId = position.Id,
            managerId = manager.Id,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsAsync<EmployeeRecord>();
        Assert.Equal("Zofia", created.FirstName);
        Assert.Equal(created.Email.ToLowerInvariant(), created.Email);
        Assert.True(created.IsActive);

        // Other employees see the basic profile, without employment data.
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var profileResponse = await employee.GetAsync($"/api/employees/{created.Id}");
        var profile = await profileResponse.ReadAsAsync<Employee>();
        Assert.Equal(new Ref(team.Id, team.Name), profile.Team);
        Assert.Equal(new Ref(position.Id, position.Name), profile.Position);
        Assert.Equal(new Ref(manager.Id, $"{manager.FirstName} {manager.LastName}"), profile.Manager);
        Assert.DoesNotContain("hireDate", await profileResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_WithEmailOfExistingEmployee_Returns409()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);

        var response = await client.PostAsJsonAsync("/api/hr/employees", new
        {
            firstName = "Jan",
            lastName = "Duplikat",
            email = "Employee@HR.local",
            hireDate = new DateOnly(2024, 1, 1),
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutHireDate_Returns400()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);

        var response = await client.PostAsJsonAsync("/api/hr/employees", new
        {
            firstName = "Jan",
            lastName = "Bezdaty",
            email = $"{Guid.NewGuid():N}@hr.local",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithEmploymentEndBeforeHireDate_Returns422()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);

        var response = await client.PostAsJsonAsync("/api/hr/employees", new
        {
            firstName = "Jan",
            lastName = "Odwrotny",
            email = $"{Guid.NewGuid():N}@hr.local",
            hireDate = new DateOnly(2024, 5, 1),
            employmentEndDate = new DateOnly(2024, 4, 30),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Update_ManagerToOwnSubordinate_Returns422()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var boss = await client.CreateEmployeeAsync();
        var subordinate = await client.CreateEmployeeAsync(managerId: boss.Id);

        var response = await client.PutAsJsonAsync($"/api/hr/employees/{boss.Id}", UpdateRequest(boss, managerId: subordinate.Id));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Problem>();
        Assert.Contains("reports to this employee", problem?.Detail);
    }

    [Fact]
    public async Task Update_ManagerToSelf_Returns422()
    {
        var client = await SignInAsync(HrSystemApiFactory.HrEmail);
        var employee = await client.CreateEmployeeAsync();

        var response = await client.PutAsJsonAsync($"/api/hr/employees/{employee.Id}", UpdateRequest(employee, managerId: employee.Id));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Update_EndedEmployment_MovesEmployeeOutOfDirectory()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var lastName = $"Odchodzący{Guid.NewGuid():N}";
        var leaving = await hr.CreateEmployeeAsync(lastName: lastName);

        var response = await hr.PutAsJsonAsync(
            $"/api/hr/employees/{leaving.Id}",
            UpdateRequest(leaving, employmentEndDate: TestDates.Today.AddDays(-7)));
        var updated = await response.ReadAsAsync<EmployeeRecord>();

        Assert.False(updated.IsActive);
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var search = Uri.EscapeDataString(lastName);
        Assert.Empty(await employee.GetFromJsonAsync<Employee[]>($"/api/employees?search={search}") ?? []);
        var former = await employee.GetFromJsonAsync<Employee[]>($"/api/employees?search={search}&includeFormer=true");
        Assert.False(Assert.Single(former ?? []).IsActive);
    }

    private static object UpdateRequest(EmployeeRecord employee, Guid? managerId = null, DateOnly? employmentEndDate = null) => new
    {
        employee.FirstName,
        employee.LastName,
        employee.HireDate,
        employmentEndDate = employmentEndDate ?? employee.EmploymentEndDate,
        teamId = employee.Team?.Id,
        positionId = employee.Position?.Id,
        managerId = managerId ?? employee.Manager?.Id,
    };

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
