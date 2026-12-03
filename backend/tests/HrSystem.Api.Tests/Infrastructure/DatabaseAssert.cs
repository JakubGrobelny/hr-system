using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Infrastructure;

internal static class DatabaseAssert
{
    /// <summary>
    /// Asserts that <paramref name="change"/> fails because PostgreSQL itself rejected it with the
    /// given SQLSTATE (see <see cref="PostgresErrorCodes"/>). The change can go through
    /// <c>SaveChanges</c> or raw SQL; raw SQL tests rules that the domain model would not even
    /// let through. Returns the error, so the test can check which constraint was violated.
    /// </summary>
    public static async Task<PostgresException> RejectsAsync(string sqlState, Func<Task> change)
    {
        var error = await Record.ExceptionAsync(change);
        var postgresError = error as PostgresException ?? (error as DbUpdateException)?.InnerException as PostgresException;

        Assert.True(postgresError is not null,
            $"Expected PostgreSQL to reject the change, but got: {error?.ToString() ?? "no exception"}");
        Assert.Equal(sqlState, postgresError.SqlState);
        return postgresError;
    }
}
