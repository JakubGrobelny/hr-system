using System.Net;
using System.Net.Http.Json;
using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Application.Common.Security;

namespace HrSystem.Api.Tests;

public sealed class ProjectsTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task Create_AsEmployee_Returns403()
    {
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);

        var response = await employee.PostAsJsonAsync("/api/projects", new { name = "Sklep", clientId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_AsManager_MakesThemTheOwnerOfAnActiveProject()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var me = await manager.GetCurrentUserAsync();
        var client = await manager.CreateCustomerAsync();

        var response = await manager.PostAsJsonAsync("/api/projects", new
        {
            name = "  Sklep internetowy  ",
            description = "Nowa wersja sklepu",
            clientId = client.Id,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var project = await response.ReadAsAsync<Project>();
        Assert.Equal("Sklep internetowy", project.Name);
        Assert.Equal(new Ref(client.Id, client.Name), project.Client);
        Assert.Equal(me.EmployeeId, project.Owner.Id);
        Assert.Equal("Active", project.Status);
        Assert.Null(project.ClosedAt);
        Assert.True(project.CanManage);
        Assert.False(project.IsMember);
        Assert.Empty(project.Members);
        Assert.Equal($"/api/projects/{project.Id}", response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task Create_WithNameTakenByAnotherProjectOfTheClient_Returns409()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await manager.CreateProjectAsync();

        var response = await manager.PostAsJsonAsync("/api/projects", new
        {
            name = project.Name.ToUpperInvariant(),
            clientId = project.Client.Id,
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithNameUsedByAnotherClient_Succeeds()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await manager.CreateProjectAsync();
        var otherClient = await manager.CreateCustomerAsync();

        var response = await manager.PostAsJsonAsync("/api/projects", new { name = project.Name, clientId = otherClient.Id });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_ForUnknownClient_Returns422()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);

        var response = await manager.PostAsJsonAsync("/api/projects", new { name = "Sklep", clientId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task GetById_AsEmployee_ShowsProjectWithoutManagementRights()
    {
        var manager = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await manager.CreateProjectAsync();

        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var seen = await (await employee.GetAsync($"/api/projects/{project.Id}")).ReadAsAsync<Project>();

        Assert.Equal(project.Name, seen.Name);
        Assert.False(seen.CanManage);
    }

    [Fact]
    public async Task Update_ByAnotherManager_Returns403()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();
        var otherManager = await SignInAsync(await factory.CreateUserAsync(Roles.Employee, Roles.Manager));

        var response = await otherManager.PutAsJsonAsync($"/api/projects/{project.Id}", UpdateRequest(project, name: "Przejęty"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Update_ByOwner_ChangesDataAndClient()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();
        var newClient = await owner.CreateCustomerAsync();

        var response = await owner.PutAsJsonAsync($"/api/projects/{project.Id}", new
        {
            name = "Aplikacja mobilna",
            description = (string?)null,
            clientId = newClient.Id,
            ownerId = project.Owner.Id,
        });

        var updated = await response.ReadAsAsync<Project>();
        Assert.Equal("Aplikacja mobilna", updated.Name);
        Assert.Null(updated.Description);
        Assert.Equal(newClient.Id, updated.Client.Id);
    }

    [Fact]
    public async Task Update_ByAdministrator_HandsProjectOverToAnotherOwner()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();
        var newOwnerEmail = await factory.CreateUserAsync(Roles.Employee, Roles.Manager);
        var newOwner = await SignInAsync(newOwnerEmail);
        var newOwnerId = (await newOwner.GetCurrentUserAsync()).EmployeeId;

        var admin = await SignInAsync(HrSystemApiFactory.AdminEmail);
        var response = await admin.PutAsJsonAsync($"/api/projects/{project.Id}", UpdateRequest(project, ownerId: newOwnerId));

        Assert.Equal(newOwnerId, (await response.ReadAsAsync<Project>()).Owner.Id);
        Assert.True((await newOwner.GetFromJsonAsync<Project>($"/api/projects/{project.Id}"))!.CanManage);
        var formerOwnerAttempt = await owner.ChangeProjectStatusAsync(project.Id, "Closed");
        Assert.Equal(HttpStatusCode.Forbidden, formerOwnerAttempt.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_FollowsTheLifecycle()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();

        var closed = await (await owner.ChangeProjectStatusAsync(project.Id, "Closed")).ReadAsAsync<Project>();
        Assert.Equal("Closed", closed.Status);
        Assert.NotNull(closed.ClosedAt);

        var reopened = await (await owner.ChangeProjectStatusAsync(project.Id, "Active")).ReadAsAsync<Project>();
        Assert.Equal("Active", reopened.Status);
        Assert.Null(reopened.ClosedAt);

        var archived = await (await owner.ChangeProjectStatusAsync(project.Id, "Archived")).ReadAsAsync<Project>();
        Assert.Equal("Archived", archived.Status);
        Assert.NotNull(archived.ClosedAt);
        Assert.NotNull(archived.ArchivedAt);

        var reopenArchived = await owner.ChangeProjectStatusAsync(project.Id, "Active");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, reopenArchived.StatusCode);

        var restored = await (await owner.ChangeProjectStatusAsync(project.Id, "Closed")).ReadAsAsync<Project>();
        Assert.Equal("Closed", restored.Status);
        Assert.Null(restored.ArchivedAt);
    }

    [Fact]
    public async Task ArchivedProject_IsReadOnly()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();
        await owner.ChangeProjectStatusAsync(project.Id, "Archived");
        var employeeId = (await (await SignInAsync(HrSystemApiFactory.EmployeeEmail)).GetCurrentUserAsync()).EmployeeId;

        var update = await owner.PutAsJsonAsync($"/api/projects/{project.Id}", UpdateRequest(project, name: "Zmiana"));
        var addMember = await owner.AddProjectMembersAsync(project.Id, employeeId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, update.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, addMember.StatusCode);
    }

    [Fact]
    public async Task ArchivedProject_NameCanBeReused_ButThenItCannotBeRestored()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var archived = await owner.CreateProjectAsync();
        await owner.ChangeProjectStatusAsync(archived.Id, "Archived");

        var successor = await owner.PostAsJsonAsync("/api/projects", new { name = archived.Name, clientId = archived.Client.Id });
        var restore = await owner.ChangeProjectStatusAsync(archived.Id, "Closed");

        Assert.Equal(HttpStatusCode.Created, successor.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, restore.StatusCode);
    }

    [Fact]
    public async Task AddMembers_AssignsEmployeesOnce()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var employeeId = (await employee.GetCurrentUserAsync()).EmployeeId;

        await (await owner.AddProjectMembersAsync(project.Id, employeeId, employeeId)).ReadAsAsync<Project>();
        var updated = await (await owner.AddProjectMembersAsync(project.Id, employeeId)).ReadAsAsync<Project>();

        Assert.Equal(employeeId, Assert.Single(updated.Members).Id);
        Assert.True((await employee.GetFromJsonAsync<Project>($"/api/projects/{project.Id}"))!.IsMember);
    }

    [Fact]
    public async Task AddMembers_ByMemberWhoIsNotTheOwner_Returns403()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        var employeeId = (await employee.GetCurrentUserAsync()).EmployeeId;
        await owner.AddProjectMembersAsync(project.Id, employeeId);

        var response = await employee.AddProjectMembersAsync(project.Id, (await owner.GetCurrentUserAsync()).EmployeeId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AddMembers_FormerEmployee_Returns422()
    {
        var hr = await SignInAsync(HrSystemApiFactory.HrEmail);
        var former = await (await hr.PostAsJsonAsync("/api/hr/employees", new
        {
            firstName = "Ewa",
            lastName = "Odeszła",
            email = $"{Guid.NewGuid():N}@hr.local",
            hireDate = new DateOnly(2020, 1, 1),
            employmentEndDate = new DateOnly(2021, 12, 31),
        })).ReadAsAsync<EmployeeRecord>();
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();

        var response = await owner.AddProjectMembersAsync(project.Id, former.Id);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task RemoveMember_UnassignsEmployee()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var project = await owner.CreateProjectAsync();
        var employeeId = (await (await SignInAsync(HrSystemApiFactory.EmployeeEmail)).GetCurrentUserAsync()).EmployeeId;
        await owner.AddProjectMembersAsync(project.Id, employeeId);

        var removed = await owner.DeleteAsync($"/api/projects/{project.Id}/members/{employeeId}");
        var removedAgain = await owner.DeleteAsync($"/api/projects/{project.Id}/members/{employeeId}");

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, removedAgain.StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<Project>($"/api/projects/{project.Id}"))!.Members);
    }

    [Fact]
    public async Task Search_FiltersByStatusAndInvolvement()
    {
        var owner = await SignInAsync(HrSystemApiFactory.ManagerEmail);
        var client = await owner.CreateCustomerAsync();
        var assigned = await owner.CreateProjectAsync(client.Id);
        var other = await owner.CreateProjectAsync(client.Id);
        var closed = await owner.CreateProjectAsync(client.Id);
        await owner.ChangeProjectStatusAsync(closed.Id, "Closed");
        var employee = await SignInAsync(HrSystemApiFactory.EmployeeEmail);
        await owner.AddProjectMembersAsync(assigned.Id, (await employee.GetCurrentUserAsync()).EmployeeId);

        var active = await employee.GetFromJsonAsync<ProjectSummary[]>($"/api/projects?clientId={client.Id}&status=Active");
        var mine = await employee.GetFromJsonAsync<ProjectSummary[]>($"/api/projects?clientId={client.Id}&mine=true");

        Assert.Equal([assigned.Id, other.Id], active!.Select(p => p.Id).Order());
        var myProject = Assert.Single(mine!);
        Assert.Equal(assigned.Id, myProject.Id);
        Assert.True(myProject.IsMember);
        Assert.False(myProject.CanManage);
        Assert.Equal(1, myProject.MemberCount);
    }

    private static object UpdateRequest(Project project, string? name = null, Guid? ownerId = null) => new
    {
        name = name ?? project.Name,
        description = project.Description,
        clientId = project.Client.Id,
        ownerId = ownerId ?? project.Owner.Id,
    };

    private async Task<HttpClient> SignInAsync(string email)
    {
        var client = factory.CreateClient();
        await client.LoginAsAsync(email);
        return client;
    }
}
