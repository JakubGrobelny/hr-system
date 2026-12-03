using HrSystem.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HrSystem.Api.Tests.Persistence;

/// <summary>
/// Runs in its own database (own fixture), because reverting the migrations drops all the data.
/// </summary>
public sealed class MigrationTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task AllMigrations_CanBeRevertedAndAppliedAgain()
    {
        await factory.ExecuteDbContextAsync(async db =>
        {
            var migrator = db.GetService<IMigrator>();

            // "0" reverts every migration (runs all Down methods, newest first).
            await migrator.MigrateAsync(Migration.InitialDatabase);
            Assert.Empty(await db.Database.GetAppliedMigrationsAsync());

            await migrator.MigrateAsync();
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        });
    }

    [Fact]
    public async Task AddOrganizationStructure_UsesProfileCreationDayAsHireDateOfExistingEmployees()
    {
        var employeeId = Guid.NewGuid();

        var hireDate = await factory.ExecuteDbContextAsync(async db =>
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(Migration.InitialDatabase);
            await migrator.MigrateAsync("InitialCreate");

            // 23:30 UTC on 14 March is already 15 March in Warsaw.
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO employees (id, first_name, last_name, email, is_active, created_at)
                VALUES ({employeeId}, 'Ewa', 'Wcześniejsza', 'ewa@hr.local', true, '2022-03-14 23:30:00+00')
                """);

            await migrator.MigrateAsync();

            return await db.Employees.Where(e => e.Id == employeeId).Select(e => e.HireDate).SingleAsync();
        });

        Assert.Equal(new DateOnly(2022, 3, 15), hireDate);
    }
}
