using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;

namespace HrSystem.Api.Tests.Infrastructure;

/// <summary>
/// One PostgreSQL server (a Docker container) shared by the whole test run and started on first use.
/// Every <see cref="HrSystemApiFactory"/> gets its own empty database on it, so test classes are
/// isolated from each other and still run in parallel. The Testcontainers resource reaper removes
/// the container when the test process exits.
/// </summary>
/// <remarks>
/// The server is set up like the db service in docker-compose.yml: it runs the same script,
/// <c>db/init/01-roles.sh</c>, which creates the database roles. The API connects as
/// <c>hr_api</c> and applies the migrations as <c>hr_migrator</c>.
/// </remarks>
internal static class PostgresServer
{
    // Same image as the db service in docker-compose.yml.
    private const string Image = "postgres:17-alpine";

    private const string MigratorPassword = "migrator";
    private const string ApiPassword = "api";

    // Copied to the test output by the project file.
    private static readonly string RolesScript = Path.Combine(AppContext.BaseDirectory, "Database", "01-roles.sh");

    private static readonly PostgreSqlContainer Container = new PostgreSqlBuilder(Image)
        .WithDatabase("hr_system")
        .WithUsername("hr")
        .WithPassword("hr")
        .WithEnvironment("DB_MIGRATOR_PASSWORD", MigratorPassword)
        .WithEnvironment("DB_API_PASSWORD", ApiPassword)
        .WithResourceMapping(File.ReadAllBytes(RolesScript), FilePath.Of("/docker-entrypoint-initdb.d/01-roles.sh"))
        .Build();

    private static readonly Lazy<Task> Startup = new(() => Container.StartAsync());

    // CREATE DATABASE copies template1 and refuses to run while another session is using it,
    // so databases are created one at a time.
    private static readonly SemaphoreSlim CreateDatabaseLock = new(1, 1);

    /// <summary>
    /// Creates an empty database owned by <c>hr_owner</c>, as the init script makes the Docker one.
    /// </summary>
    public static async Task<TestDatabase> CreateDatabaseAsync()
    {
        await Startup.Value;

        var databaseName = $"hr_tests_{Guid.NewGuid():N}";

        await CreateDatabaseLock.WaitAsync();
        try
        {
            await using var connection = new NpgsqlConnection(Container.GetConnectionString());
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\" OWNER hr_owner", connection);
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            CreateDatabaseLock.Release();
        }

        return new TestDatabase(
            Application: ConnectionString(databaseName, "hr_api", ApiPassword),
            Migrations: ConnectionString(databaseName, "hr_migrator", MigratorPassword));
    }

    private static string ConnectionString(string database, string username, string password) =>
        new NpgsqlConnectionStringBuilder(Container.GetConnectionString())
        {
            Database = database,
            Username = username,
            Password = password,
        }.ConnectionString;
}

/// <summary>The connection strings of a test database: the API's role and the migrations' role.</summary>
internal sealed record TestDatabase(string Application, string Migrations);
