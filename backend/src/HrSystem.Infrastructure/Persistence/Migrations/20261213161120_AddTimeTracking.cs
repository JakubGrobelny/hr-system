using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTimeTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .Annotation("Npgsql:Enum:project_status", "active,archived,closed")
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .OldAnnotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .OldAnnotation("Npgsql:Enum:project_status", "active,archived,closed");

            migrationBuilder.CreateTable(
                name: "time_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    work_date = table.Column<DateOnly>(type: "date", nullable: false, computedColumnSql: "((started_at) AT TIME ZONE 'Europe/Warsaw')::date", stored: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_time_entries", x => x.id);
                    table.CheckConstraint("ck_time_entries_description_not_blank", "btrim(description) <> ''");
                    table.CheckConstraint("ck_time_entries_period", "ended_at IS NULL OR ended_at > started_at");
                    table.CheckConstraint("ck_time_entries_single_day", "ended_at IS NULL OR ((ended_at - interval '1 microsecond') AT TIME ZONE 'Europe/Warsaw')::date = ((started_at) AT TIME ZONE 'Europe/Warsaw')::date");
                    table.ForeignKey(
                        name: "fk_time_entries_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_time_entries_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_employee_id_work_date",
                table: "time_entries",
                columns: new[] { "employee_id", "work_date" });

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_project_id",
                table: "time_entries",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_time_entries_running",
                table: "time_entries",
                column: "employee_id",
                filter: "ended_at IS NULL");

            // Hand-written: EF Core cannot express exclusion constraints and triggers.

            // An employee's entries cannot overlap. A running timer (ended_at IS NULL) is an
            // unbounded range, so it overlaps every later entry, and two timers cannot run at once.
            migrationBuilder.Sql("""
                ALTER TABLE time_entries ADD CONSTRAINT ex_time_entries_no_overlap
                    EXCLUDE USING gist (employee_id WITH =, tstzrange(started_at, ended_at) WITH &&);
                """);

            // New time can be registered (an entry inserted or moved to another project) only in an
            // active project the employee is a member of. Entries of an archived project are
            // read-only, except a timer still running in it, which can be stopped or discarded.
            // FOR SHARE locks the project and membership rows until the end of the transaction, so a
            // concurrent change of the project's status or members waits instead of slipping through.
            migrationBuilder.Sql("""
                CREATE FUNCTION time_entries_check_project_rules() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    current_status project_status;
                BEGIN
                    IF TG_OP IN ('UPDATE', 'DELETE') AND OLD.ended_at IS NOT NULL THEN
                        SELECT p.status INTO current_status FROM projects p WHERE p.id = OLD.project_id FOR SHARE;
                        IF current_status = 'archived' THEN
                            RAISE EXCEPTION 'Time entries of an archived project cannot be changed.'
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_time_entries_project_not_archived';
                        END IF;
                    END IF;

                    IF TG_OP = 'DELETE' THEN
                        RETURN OLD;
                    END IF;

                    IF TG_OP = 'INSERT' OR NEW.project_id <> OLD.project_id THEN
                        SELECT p.status INTO current_status FROM projects p WHERE p.id = NEW.project_id FOR SHARE;
                        IF current_status IS DISTINCT FROM 'active' THEN
                            RAISE EXCEPTION 'Time can be registered only in active projects.'
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_time_entries_project_active';
                        END IF;

                        PERFORM FROM project_members m
                        WHERE m.project_id = NEW.project_id AND m.employee_id = NEW.employee_id
                        FOR SHARE;
                        IF NOT FOUND THEN
                            RAISE EXCEPTION 'Time can be registered only in projects the employee is assigned to.'
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_time_entries_project_member';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER trg_time_entries_project_rules
                    BEFORE INSERT OR UPDATE OR DELETE ON time_entries
                    FOR EACH ROW EXECUTE FUNCTION time_entries_check_project_rules();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Dropping the table drops its trigger and constraints; the function has to go separately.
            migrationBuilder.DropTable(
                name: "time_entries");

            migrationBuilder.Sql("DROP FUNCTION time_entries_check_project_rules();");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .Annotation("Npgsql:Enum:project_status", "active,archived,closed")
                .OldAnnotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .OldAnnotation("Npgsql:Enum:project_status", "active,archived,closed")
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
        }
    }
}
