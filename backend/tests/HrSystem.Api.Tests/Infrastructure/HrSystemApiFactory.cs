using HrSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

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

    private string? _connectionString;

    public async Task InitializeAsync()
    {
        _connectionString = await PostgresServer.CreateDatabaseAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    /// <summary>Runs <paramref name="action"/> with a new <see cref="AppDbContext"/>, e.g. to arrange data or inspect the database.</summary>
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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = _connectionString
            ?? throw new InvalidOperationException("The test database is created in InitializeAsync, before the host starts.");

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", connectionString);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", Password);
        builder.UseSetting("Seed:DemoUsers", "true");
        builder.UseSetting("Seed:DemoUsersPassword", Password);
    }
}
