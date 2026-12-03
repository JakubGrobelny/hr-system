using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.ErrorHandling;

/// <summary>
/// Translates exceptions thrown by the application and domain layers into
/// RFC 9457 problem details responses.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found", exception.Message),
            ForbiddenAccessException => (StatusCodes.Status403Forbidden, "Forbidden", exception.Message),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict", exception.Message),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "Business rule violation", exception.Message),
            DbUpdateException { InnerException: PostgresException postgresError } => FromDatabaseError(postgresError),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred", null),
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else if (exception is DbUpdateException)
        {
            // Normally the application rejects such changes first; reaching the database
            // constraint usually means a concurrent change.
            logger.LogWarning(exception, "Database rejected a change while processing {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = statusCode,
                Title = title,
                // Never leak internals (SQL, constraint names, stack traces) to the client.
                Detail = detail,
            },
        });
    }

    /// <summary>Integrity rules enforced by PostgreSQL (constraints, triggers) map to client errors.</summary>
    private static (int StatusCode, string Title, string? Detail) FromDatabaseError(PostgresException error) =>
        error.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.ForeignKeyViolation =>
                (StatusCodes.Status409Conflict, "Conflict", "The change conflicts with existing data."),
            PostgresErrorCodes.CheckViolation =>
                (StatusCodes.Status422UnprocessableEntity, "Business rule violation", "The change violates a data integrity rule."),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred", null),
        };
}
