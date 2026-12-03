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
}
