using HrSystem.Infrastructure;
using HrSystem.Infrastructure.Identity;
using HrSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using DomainEmployee = HrSystem.Domain.Employees.Employee;

namespace HrSystem.Api.Tests.Infrastructure;

/// <summary>
/// Hosts the real API in memory against a real PostgreSQL database. Each instance (one per test
/// class, through <see cref="IClassFixture{TFixture}"/>) gets its own empty database from
/// <see cref="PostgresServer"/>, which the API migrates and seeds on startup as it does in production.
/// Tests in one class share that database, so they must not depend on each other's data.
/// </summary>
public sealed class HrSystemApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@hr.local";
    public const string HrEmail = "hr@hr.local";
    public const string ManagerEmail = "manager@hr.local";
    public const string EmployeeEmail = "employee@hr.local";
    public const string Password = "Test123!";

    private TestDatabase? _database;

    /// <summary>The API's clock; tests of time-dependent features move it forward.</summary>
    public TestClock Clock { get; } = new();

    public async Task InitializeAsync()
    {
        _database = await PostgresServer.CreateDatabaseAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    /// <summary>
    /// Runs <paramref name="action"/> with a new <see cref="AppDbContext"/>, e.g. to arrange data or
    /// inspect the database. It connects as the API does, with the application's privileges.
    /// </summary>
    public async Task<T> ExecuteDbContextAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <inheritdoc cref="ExecuteDbContextAsync{T}"/>
    public async Task ExecuteDbContextAsync(Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>
    /// Runs <paramref name="action"/> with a new <see cref="AppDbContext"/> connected as the schema
    /// owner (through <c>hr_migrator</c>), e.g. to apply migrations or to check that a trigger also
    /// stops changes the application's role has no privilege for.
    /// </summary>
    public async Task<T> ExecuteAsOwnerAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        var database = _database ?? throw new InvalidOperationException("The test database is created in InitializeAsync.");
        var options = new DbContextOptionsBuilder<AppDbContext>();
        options.UseDatabase(database.Migrations);
        await using var db = new AppDbContext(options.Options, Clock);
        return await action(db);
    }

    /// <inheritdoc cref="ExecuteAsOwnerAsync{T}"/>
    public Task ExecuteAsOwnerAsync(Func<AppDbContext, Task> action) =>
        ExecuteAsOwnerAsync(async db =>
        {
            await action(db);
            return true;
        });

    /// <summary>
    /// Creates another user account with an employee profile and the given roles, e.g. a second
    /// manager. Returns its e-mail; the password is <see cref="Password"/>.
    /// </summary>
    public async Task<string> CreateUserAsync(params string[] roles)
    {
        await using var scope = Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"{Guid.NewGuid():N}@hr.local";
        var employee = new DomainEmployee("Test", "Użytkownik", email, new DateOnly(2024, 1, 1));
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Employee = employee,
            EmployeeId = employee.Id,
        };

        Assert.True((await userManager.CreateAsync(user, Password)).Succeeded);
        Assert.True((await userManager.AddToRolesAsync(user, roles)).Succeeded);
        return email;
    }

    /// <summary>Makes <paramref name="managerId"/> the employee's direct manager (null: no manager).</summary>
    public Task SetManagerAsync(Guid employeeId, Guid? managerId) =>
        ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.SingleAsync(e => e.Id == employeeId);
            employee.ReportTo(managerId);
            await db.SaveChangesAsync();
        });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var database = _database
            ?? throw new InvalidOperationException("The test database is created in InitializeAsync, before the host starts.");

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", database.Application);
        builder.UseSetting("ConnectionStrings:Migrations", database.Migrations);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", Password);
        builder.UseSetting("Seed:DemoUsers", "true");
        builder.UseSetting("Seed:DemoUsersPassword", Password);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}
