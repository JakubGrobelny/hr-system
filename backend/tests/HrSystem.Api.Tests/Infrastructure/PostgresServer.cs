using Npgsql;
using Testcontainers.PostgreSql;

namespace HrSystem.Api.Tests.Infrastructure;

/// <summary>
/// One PostgreSQL server (a Docker container) shared by the whole test run and started on first use.
/// Every <see cref="HrSystemApiFactory"/> gets its own empty database on it, so test classes are
/// isolated from each other and still run in parallel. The Testcontainers resource reaper removes
/// the container when the test process exits.
/// </summary>
internal static class PostgresServer
{
    // Same image as the db service in docker-compose.yml.
    private const string Image = "postgres:17-alpine";

    private static readonly PostgreSqlContainer Container = new PostgreSqlBuilder(Image).Build();
    private static readonly Lazy<Task> Startup = new(() => Container.StartAsync());

    // CREATE DATABASE copies template1 and refuses to run while another session is using it,
    // so databases are created one at a time.
    private static readonly SemaphoreSlim CreateDatabaseLock = new(1, 1);

    /// <summary>Creates an empty database and returns a connection string for it.</summary>
    public static async Task<string> CreateDatabaseAsync()
    {
        await Startup.Value;

        var databaseName = $"hr_tests_{Guid.NewGuid():N}";

        await CreateDatabaseLock.WaitAsync();
        try
        {
            await using var connection = new NpgsqlConnection(Container.GetConnectionString());
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection);
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            CreateDatabaseLock.Release();
        }

        return new NpgsqlConnectionStringBuilder(Container.GetConnectionString()) { Database = databaseName }.ConnectionString;
    }
}
