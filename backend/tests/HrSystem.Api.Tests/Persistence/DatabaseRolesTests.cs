using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

/// <summary>
/// The database roles (db/init/01-roles.sh and the AddDatabaseRoles migration). The API connects as
/// <c>hr_api</c>, a member of <c>hr_app</c>, which may change data but not the schema or the history;
/// the schema belongs to <c>hr_owner</c>. Every other API test runs as <c>hr_api</c> too, so together
/// they show that the application's privileges are enough for all its features.
/// </summary>
public sealed class DatabaseRolesTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task Application_UsesItsOwnRole_AndMigrationsRunAsTheOwner()
    {
        var application = await factory.ExecuteDbContextAsync(db => CurrentUserAsync(db));
        // hr_migrator's sessions act as hr_owner.
        var migrations = await factory.ExecuteAsOwnerAsync(db => CurrentUserAsync(db));

        Assert.Equal("hr_api", application);
        Assert.Equal("hr_owner", migrations);
    }

    [Fact]
    public async Task SchemaObjects_BelongToTheOwnerRole()
    {
        // Tables, views, sequences, functions and enum types; not what the btree_gist extension adds.
        var ownedByOthers = await factory.ExecuteDbContextAsync(db => db.Database.SqlQueryRaw<string>("""
            SELECT c.relname || ' (' || pg_get_userbyid(c.relowner) || ')' AS "Value"
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p', 'v', 'm', 'S')
              AND pg_get_userbyid(c.relowner) <> 'hr_owner'
            UNION ALL
            SELECT p.proname || ' (' || pg_get_userbyid(p.proowner) || ')'
            FROM pg_proc p
            JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE n.nspname = 'public'
              AND pg_get_userbyid(p.proowner) <> 'hr_owner'
              AND NOT EXISTS (
                  SELECT FROM pg_depend d
                  WHERE d.classid = 'pg_proc'::regclass AND d.objid = p.oid AND d.deptype = 'e')
            UNION ALL
            SELECT t.typname || ' (' || pg_get_userbyid(t.typowner) || ')'
            FROM pg_type t
            JOIN pg_namespace n ON n.oid = t.typnamespace
            WHERE n.nspname = 'public' AND t.typtype = 'e'
              AND pg_get_userbyid(t.typowner) <> 'hr_owner'
            """).ToListAsync());

        Assert.Empty(ownedByOthers);
    }

    [Theory]
    [InlineData("CREATE TABLE intruders (id integer)")]
    [InlineData("DROP TABLE notifications")]
    [InlineData("ALTER TABLE leave_adjustments DISABLE TRIGGER USER")]
    [InlineData("TRUNCATE time_entries CASCADE")]
    [InlineData("INSERT INTO timesheet_history (timesheet_id, status, changed_at, changed_by_id) VALUES (gen_random_uuid(), 'submitted', now(), gen_random_uuid())")]
    [InlineData("UPDATE timesheet_history SET comment = 'Zmieniona historia'")]
    [InlineData("DELETE FROM timesheet_history")]
    [InlineData("UPDATE leave_adjustments SET reason = 'Zmieniona korekta'")]
    [InlineData("DELETE FROM leave_adjustments")]
    [InlineData("UPDATE closed_periods SET closed_at = now()")]
    [InlineData("DELETE FROM closed_periods")]
    [InlineData("DELETE FROM absence_requests")]
    [InlineData("DELETE FROM timesheets")]
    [InlineData("DELETE FROM deputy_assignments")]
    [InlineData("DELETE FROM \"__EFMigrationsHistory\"")]
    public async Task Application_CannotChangeTheSchemaOrWhatIsKeptAsHistory(string sql)
    {
        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.InsufficientPrivilege, () =>
            factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlRawAsync(sql)));

        Assert.Null(error.ConstraintName);
    }

    [Fact]
    public async Task ReadOnlyRole_ReadsEveryTable_AndChangesNone()
    {
        var wrongPrivileges = await factory.ExecuteDbContextAsync(db => db.Database.SqlQueryRaw<string>("""
            SELECT c.relname AS "Value"
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p', 'v', 'm')
              AND (NOT has_table_privilege('hr_readonly', c.oid, 'SELECT')
                   OR has_table_privilege('hr_readonly', c.oid, 'INSERT, UPDATE, DELETE, TRUNCATE'))
            """).ToListAsync());

        Assert.Empty(wrongPrivileges);
    }

    [Fact]
    public async Task OnlyTheDatabaseRoles_CanConnect_AndNobodyElseCanCreateObjects()
    {
        var privileges = await factory.ExecuteDbContextAsync(db => db.Database.SqlQueryRaw<bool>("""
            SELECT unnest(ARRAY[
                has_database_privilege('public', current_database(), 'CONNECT'),
                has_database_privilege('public', current_database(), 'TEMPORARY'),
                has_schema_privilege('public', 'public', 'CREATE'),
                has_schema_privilege('hr_app', 'public', 'CREATE'),
                has_database_privilege('hr_app', current_database(), 'CONNECT'),
                has_database_privilege('hr_readonly', current_database(), 'CONNECT')]) AS "Value"
            """).ToListAsync());

        Assert.Equal(new[] { false, false, false, false, true, true }, privileges);
    }

    private static Task<string> CurrentUserAsync(AppDbContext db) =>
        db.Database.SqlQueryRaw<string>("SELECT current_user::text AS \"Value\"").SingleAsync();
}
