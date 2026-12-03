using HrSystem.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

// Inside the namespace, so they take precedence over the API response records with the same names.
using Employee = HrSystem.Domain.Employees.Employee;
using Team = HrSystem.Domain.Organization.Team;

/// <summary>Integrity rules of the organization structure, enforced by PostgreSQL.</summary>
public sealed class OrganizationDatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task Team_WithNameDifferingOnlyInCase_IsRejected()
    {
        var name = $"Backend {Guid.NewGuid():N}";
        await AddAsync(new Team(name, description: null));

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.UniqueViolation, () =>
            AddAsync(new Team(name.ToUpperInvariant(), description: null)));

        Assert.Equal("ix_teams_name", error.ConstraintName);
    }

    [Fact]
    public async Task Position_WithBlankName_IsRejected()
    {
        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"INSERT INTO positions (id, name, created_at) VALUES ({Guid.NewGuid()}, {"   "}, now())")));

        Assert.Equal("ck_positions_name_not_blank", error.ConstraintName);
    }

    [Fact]
    public async Task Team_WithMembers_CannotBeDeleted()
    {
        var team = new Team($"Team {Guid.NewGuid():N}", description: null);
        await AddAsync(team);
        await AddEmployeeAsync(teamId: team.Id);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ForeignKeyViolation, () =>
            factory.ExecuteDbContextAsync(async db =>
            {
                db.Teams.Remove(await db.Teams.SingleAsync(t => t.Id == team.Id));
                await db.SaveChangesAsync();
            }));

        Assert.Equal("fk_employees_teams_team_id", error.ConstraintName);
    }

    [Fact]
    public async Task Employee_WithEmploymentEndBeforeHireDate_IsRejected()
    {
        var employee = await AddEmployeeAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"UPDATE employees SET employment_end_date = hire_date - 1 WHERE id = {employee.Id}")));

        Assert.Equal("ck_employees_employment_period", error.ConstraintName);
    }

    [Fact]
    public async Task Employee_ReportingToThemselves_IsRejected()
    {
        var employee = await AddEmployeeAsync();

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(
                $"UPDATE employees SET manager_id = id WHERE id = {employee.Id}")));

        Assert.Equal("ck_employees_manager_not_self", error.ConstraintName);
    }

    [Fact]
    public async Task Employee_ReportingToTheirIndirectSubordinate_IsRejected()
    {
        // c reports to b, b reports to a. Making a report to c would close a cycle.
        var a = await AddEmployeeAsync();
        var b = await AddEmployeeAsync(managerId: a.Id);
        var c = await AddEmployeeAsync(managerId: b.Id);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            SetManagerAsync(a.Id, c.Id));

        Assert.Equal("ck_employees_manager_hierarchy", error.ConstraintName);
    }

    [Fact]
    public async Task Employee_MovedWithinTheHierarchy_IsAccepted()
    {
        // c reports to b, b reports to a. Making c report to a directly is not a cycle.
        var a = await AddEmployeeAsync();
        var b = await AddEmployeeAsync(managerId: a.Id);
        var c = await AddEmployeeAsync(managerId: b.Id);

        await SetManagerAsync(c.Id, a.Id);

        var managerId = await factory.ExecuteDbContextAsync(db =>
            db.Employees.Where(e => e.Id == c.Id).Select(e => e.ManagerId).SingleAsync());
        Assert.Equal(a.Id, managerId);
    }

    private Task SetManagerAsync(Guid employeeId, Guid managerId) =>
        factory.ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == employeeId);
            employee.ReportTo(managerId);
            await db.SaveChangesAsync();
        });

    private async Task<Employee> AddEmployeeAsync(Guid? managerId = null, Guid? teamId = null)
    {
        var employee = new Employee("Test", "Pracownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2024, 1, 1));
        employee.ReportTo(managerId);
        employee.AssignTo(teamId, positionId: null);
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
