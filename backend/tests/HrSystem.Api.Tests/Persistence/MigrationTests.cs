using HrSystem.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HrSystem.Api.Tests.Persistence;

/// <summary>
/// Runs in its own database (own fixture), because reverting the migrations drops all the data.
/// Migrations change the schema, so they run as its owner, as the API's migration step does.
/// </summary>
public sealed class MigrationTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task AllMigrations_CanBeRevertedAndAppliedAgain()
    {
        await factory.ExecuteAsOwnerAsync(async db =>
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

        var hireDate = await factory.ExecuteAsOwnerAsync(async db =>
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

    [Fact]
    public async Task AddPartTime_KeepsExistingEmployeesFullTime_AndCountsTheirLeaveIn8HourDays()
    {
        var (employeeId, managerId, requestId, adjustmentId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var result = await factory.ExecuteAsOwnerAsync(async db =>
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(Migration.InitialDatabase);
            await migrator.MigrateAsync("AddDeputies");

            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO employees (id, first_name, last_name, email, hire_date, prior_seniority_months, is_first_job, created_at)
                VALUES ({managerId}, 'Anna', 'Kierownik', 'anna@hr.local', '2020-01-01', 0, false, now()),
                       ({employeeId}, 'Jan', 'Pracownik', 'jan@hr.local', '2020-01-01', 0, false, now());
                """);
            // An approved absence in a month closed since: the migration cannot update it.
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO absence_requests (id, employee_id, type, start_date, end_date, working_days, status, created_at)
                VALUES ({requestId}, {employeeId}, 'annual_leave', '2023-05-08', '2023-05-12', 5, 'pending', now());
                """);
            await db.Database.ExecuteSqlAsync(
                $"UPDATE absence_requests SET status = 'approved', decided_at = now(), decided_by_id = {managerId} WHERE id = {requestId}");
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO closed_periods (id, start_date, end_date, closed_at, closed_by_id)
                VALUES ({Guid.NewGuid()}, '2023-05-01', '2023-05-31', now(), {managerId});
                """);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO leave_adjustments (id, employee_id, year, days, reason, created_by_id, created_at)
                VALUES ({adjustmentId}, {employeeId}, 2023, -3, 'Urlop wykorzystany u poprzedniego pracodawcy', {managerId}, now());
                """);

            await migrator.MigrateAsync();

            return new
            {
                Employee = await db.Employees.Where(e => e.Id == employeeId)
                    .Select(e => new { e.WorkingTimeNumerator, e.WorkingTimeDenominator }).SingleAsync(),
                RequestMinutes = await db.AbsenceRequests.Where(r => r.Id == requestId).Select(r => r.WorkingMinutes).SingleAsync(),
                AdjustmentMinutes = await db.LeaveAdjustments.Where(a => a.Id == adjustmentId).Select(a => a.Minutes).SingleAsync(),
            };
        });

        Assert.Equal((1, 1), (result.Employee.WorkingTimeNumerator, result.Employee.WorkingTimeDenominator));
        Assert.Equal(5 * 480, result.RequestMinutes);
        Assert.Equal(-3 * 480, result.AdjustmentMinutes);
    }
}
