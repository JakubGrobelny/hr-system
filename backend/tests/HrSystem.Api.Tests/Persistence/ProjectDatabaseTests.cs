using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

// Inside the namespace, so they take precedence over the API response records with the same names.
using Client = HrSystem.Domain.Projects.Client;
using Employee = HrSystem.Domain.Employees.Employee;
using Project = HrSystem.Domain.Projects.Project;

/// <summary>Integrity rules of projects, enforced by PostgreSQL.</summary>
public sealed class ProjectDatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task Status_OutsideTheEnumType_IsRejected()
    {
        var project = await AddProjectAsync();

        await DatabaseAssert.RejectsAsync(PostgresErrorCodes.InvalidTextRepresentation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"UPDATE projects SET status = 'paused' WHERE id = {project.Id}")));
    }

    [Fact]
    public async Task Status_IsStoredAsEnumLabel()
    {
        var project = await AddProjectAsync();
        await factory.ExecuteDbContextAsync(async db =>
        {
            var tracked = await db.Projects.SingleAsync(p => p.Id == project.Id);
            tracked.ChangeStatus(ProjectStatus.Closed, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        });

        var label = await factory.ExecuteDbContextAsync(db => db.Database
            .SqlQuery<string>($"SELECT status::text AS \"Value\" FROM projects WHERE id = {project.Id}")
            .SingleAsync());

        Assert.Equal("closed", label);
    }

    [Fact]
    public async Task ClosedProject_WithoutClosingTime_IsRejected()
    {
        var project = await AddProjectAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"UPDATE projects SET status = 'closed' WHERE id = {project.Id}")));

        Assert.Equal("ck_projects_status_dates", error.ConstraintName);
    }

    [Fact]
    public async Task ArchivedProject_WithoutArchivingTime_IsRejected()
    {
        var project = await AddProjectAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"UPDATE projects SET status = 'archived', closed_at = now() WHERE id = {project.Id}")));

        Assert.Equal("ck_projects_status_dates", error.ConstraintName);
    }

    [Fact]
    public async Task ActiveProjects_OfOneClient_HaveUniqueNamesRegardlessOfCase()
    {
        var project = await AddProjectAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.UniqueViolation, () =>
            AddAsync(new Project(project.Name.ToUpperInvariant(), null, project.ClientId, project.OwnerId)));

        Assert.Equal("ix_projects_client_id_name", error.ConstraintName);
    }

    [Fact]
    public async Task ArchivedProject_DoesNotBlockItsName()
    {
        var archived = await AddProjectAsync();
        await factory.ExecuteDbContextAsync(async db =>
        {
            var tracked = await db.Projects.SingleAsync(p => p.Id == archived.Id);
            tracked.ChangeStatus(ProjectStatus.Archived, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        });

        await AddAsync(new Project(archived.Name, null, archived.ClientId, archived.OwnerId));

        var count = await factory.ExecuteDbContextAsync(db =>
            db.Projects.CountAsync(p => p.ClientId == archived.ClientId && p.Name == archived.Name));
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task Employee_CannotBeAssignedToAProjectTwice()
    {
        var project = await AddProjectAsync();
        var employee = await AddEmployeeAsync();
        var insert = $"INSERT INTO project_members (project_id, employee_id, added_at) VALUES ('{project.Id}', '{employee.Id}', now())";
        await factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlRawAsync(insert));

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.UniqueViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlRawAsync(insert)));

        Assert.Equal("pk_project_members", error.ConstraintName);
    }

    [Fact]
    public async Task Client_WithProjects_CannotBeDeleted()
    {
        var project = await AddProjectAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ForeignKeyViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"DELETE FROM clients WHERE id = {project.ClientId}")));

        Assert.Equal("fk_projects_clients_client_id", error.ConstraintName);
    }

    [Fact]
    public async Task Employee_AssignedToAProject_CannotBeDeleted()
    {
        var project = await AddProjectAsync();
        var employee = await AddEmployeeAsync();
        await factory.ExecuteDbContextAsync(async db =>
        {
            var tracked = await db.Projects.Include(p => p.Members).SingleAsync(p => p.Id == project.Id);
            tracked.AddMember(employee.Id, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        });

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ForeignKeyViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"DELETE FROM employees WHERE id = {employee.Id}")));

        Assert.Equal("fk_project_members_employees_employee_id", error.ConstraintName);
    }

    private async Task<Project> AddProjectAsync()
    {
        var client = new Client($"Klient {Guid.NewGuid():N}");
        await AddAsync(client);
        var owner = await AddEmployeeAsync();
        var project = new Project($"Projekt {Guid.NewGuid():N}", null, client.Id, owner.Id);
        await AddAsync(project);
        return project;
    }

    private async Task<Employee> AddEmployeeAsync()
    {
        var employee = new Employee("Test", "Pracownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2024, 1, 1));
        await AddAsync(employee);
        return employee;
    }

    private Task AddAsync(object entity) =>
        factory.ExecuteDbContextAsync(db =>
        {
            db.Add(entity);
            return db.SaveChangesAsync();
        });
}
