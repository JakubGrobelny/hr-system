using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Infrastructure;

internal static class DatabaseAssert
{
    /// <summary>
    /// Asserts that <paramref name="save"/> fails because PostgreSQL itself rejected the change with
    /// the given SQLSTATE (see <see cref="PostgresErrorCodes"/>). Returns the error so the test can
    /// also check which constraint was violated.
    /// </summary>
    public static async Task<PostgresException> RejectsAsync(string sqlState, Func<Task> save)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(save);
        var postgresError = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(sqlState, postgresError.SqlState);
        return postgresError;
    }
}
