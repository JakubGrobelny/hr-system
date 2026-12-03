using HrSystem.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

// Inside the namespace, so it takes precedence over the API response record HrSystem.Api.Tests.Employee.
using Employee = HrSystem.Domain.Employees.Employee;

/// <summary>
/// Behaviour that depends on the real PostgreSQL database: the migrations, and the rules the
/// database enforces on its own, regardless of what the application code does.
/// </summary>
public sealed class DatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task Startup_AppliesAllMigrations()
    {
        var (all, applied) = await factory.ExecuteDbContextAsync(async db =>
            (db.Database.GetMigrations().ToList(), (await db.Database.GetAppliedMigrationsAsync()).ToList()));

        Assert.NotEmpty(all);
        Assert.Equal(all, applied);
    }

    [Fact]
    public async Task Model_HasNoChangesMissingFromMigrations()
    {
        var hasPendingChanges = await factory.ExecuteDbContextAsync(db => Task.FromResult(db.Database.HasPendingModelChanges()));

        Assert.False(hasPendingChanges, "The EF Core model has changes that no migration covers - add a migration.");
    }

    [Fact]
    public async Task Employee_WithDuplicateEmail_IsRejected()
    {
        var email = $"{Guid.NewGuid():N}@hr.local";
        await factory.ExecuteDbContextAsync(db =>
        {
            db.Employees.Add(new Employee("Ewa", "Zielińska", email, new DateOnly(2024, 1, 1)));
            return db.SaveChangesAsync();
        });

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.UniqueViolation, () =>
            factory.ExecuteDbContextAsync(db =>
            {
                db.Employees.Add(new Employee("Ewa", "Zielińska-Nowak", email, new DateOnly(2024, 1, 1)));
                return db.SaveChangesAsync();
            }));

        Assert.Equal("ix_employees_email", error.ConstraintName);
    }

    [Fact]
    public async Task Employee_WithUserAccount_CannotBeDeleted()
    {
        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ForeignKeyViolation, () =>
            factory.ExecuteDbContextAsync(async db =>
            {
                var employee = await db.Employees.SingleAsync(e => e.Email == HrSystemApiFactory.EmployeeEmail);
                db.Employees.Remove(employee);
                await db.SaveChangesAsync();
            }));

        Assert.Equal("fk_users_employees_employee_id", error.ConstraintName);
    }
}
