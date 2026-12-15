using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Least privilege for the application: the API connects as a login role in <c>hr_app</c>, which
    /// may read and change data but not the schema. It cannot truncate tables, disable triggers (only
    /// the owner can), or change what the database keeps as history. <c>hr_readonly</c> may only read.
    /// The schema belongs to the role that runs the migrations (<c>hr_owner</c> in Docker, see
    /// <c>db/init/01-roles.sh</c>, which also creates the login roles).
    /// </summary>
    /// <remarks>
    /// Tables added by later migrations get the same privileges by default (ALTER DEFAULT PRIVILEGES
    /// for the migrating role). A later append-only table needs its own REVOKE, and a
    /// <c>CREATE OR REPLACE</c> of <c>timesheets_record_history()</c> has to keep SECURITY DEFINER.
    /// </remarks>
    public partial class AddDatabaseRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Roles belong to the whole server. The deployment creates them before the first
            // migration (the migrating role does not need CREATEROLE then); a database server without
            // them, e.g. a developer's own, gets them here.
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    group_role text;
                BEGIN
                    FOREACH group_role IN ARRAY ARRAY['hr_app', 'hr_readonly'] LOOP
                        IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = group_role) THEN
                            EXECUTE format('CREATE ROLE %I NOLOGIN', group_role);
                        END IF;
                    END LOOP;
                EXCEPTION
                    -- Created at the same time by a migration of another database on the server.
                    WHEN duplicate_object OR unique_violation THEN NULL;
                END;
                $$;
                """);

            // Only the two roles may connect; nobody else may create objects in the schema.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    EXECUTE format('REVOKE ALL ON DATABASE %I FROM PUBLIC', current_database());
                    EXECUTE format('GRANT CONNECT ON DATABASE %I TO hr_app, hr_readonly', current_database());
                END;
                $$;

                REVOKE CREATE ON SCHEMA public FROM PUBLIC;
                GRANT USAGE ON SCHEMA public TO hr_app, hr_readonly;
                """);

            // The application reads and changes data. What the triggers forbid anyway is not granted
            // either (defence in depth): history is only appended, closing a month and corrections are
            // final, and requests, timesheets and deputy assignments are never deleted.
            migrationBuilder.Sql("""
                GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO hr_app;
                GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO hr_app;

                REVOKE INSERT, UPDATE, DELETE ON "__EFMigrationsHistory", weekly_work_time, timesheet_history FROM hr_app;
                REVOKE UPDATE, DELETE ON leave_adjustments, closed_periods FROM hr_app;
                REVOKE DELETE ON absence_requests, timesheets, deputy_assignments FROM hr_app;

                GRANT SELECT ON ALL TABLES IN SCHEMA public TO hr_readonly;
                GRANT SELECT ON ALL SEQUENCES IN SCHEMA public TO hr_readonly;
                """);

            // The application cannot write the timesheet history: the trigger writes it with the
            // rights of the function's owner. A fixed search_path keeps such a function from running
            // objects of the caller's choosing.
            migrationBuilder.Sql("""
                ALTER FUNCTION timesheets_record_history() SECURITY DEFINER SET search_path = public, pg_temp;
                """);

            // The same privileges for tables and sequences the migrating role creates later.
            migrationBuilder.Sql("""
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO hr_app;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO hr_app;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO hr_readonly;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON SEQUENCES TO hr_readonly;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The roles stay: other databases on the server may use them.
            migrationBuilder.Sql("""
                ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON TABLES FROM hr_app, hr_readonly;
                ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON SEQUENCES FROM hr_app, hr_readonly;

                ALTER FUNCTION timesheets_record_history() SECURITY INVOKER RESET search_path;

                REVOKE ALL ON ALL TABLES IN SCHEMA public FROM hr_app, hr_readonly;
                REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM hr_app, hr_readonly;
                REVOKE USAGE ON SCHEMA public FROM hr_app, hr_readonly;

                DO $$
                BEGIN
                    EXECUTE format('REVOKE CONNECT ON DATABASE %I FROM hr_app, hr_readonly', current_database());
                    EXECUTE format('GRANT CONNECT, TEMPORARY ON DATABASE %I TO PUBLIC', current_database());
                END;
                $$;
                """);
        }
    }
}
