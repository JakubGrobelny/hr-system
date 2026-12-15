using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeputies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications");

            // notification_type gets its new values by hand instead of through AlterDatabase: the
            // Down method has to remove them again, which the generated statements cannot do. They
            // cannot be used in this transaction, so ck_notifications_subject compares the type as text.
            migrationBuilder.Sql("""
                ALTER TYPE notification_type ADD VALUE 'deputy_assigned';
                ALTER TYPE notification_type ADD VALUE 'deputy_revoked';
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "deputy_assignment_id",
                table: "notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "deputy_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    principal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    deputy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    revoked_by_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deputy_assignments", x => x.id);
                    table.CheckConstraint("ck_deputy_assignments_not_self", "deputy_id <> principal_id");
                    table.CheckConstraint("ck_deputy_assignments_period", "start_date <= end_date");
                    table.CheckConstraint("ck_deputy_assignments_revocation", "(revoked_at IS NULL) = (revoked_by_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_deputy_assignments_employees_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deputy_assignments_employees_deputy_id",
                        column: x => x.deputy_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deputy_assignments_employees_principal_id",
                        column: x => x.principal_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deputy_assignments_employees_revoked_by_id",
                        column: x => x.revoked_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_deputy_assignment_id",
                table: "notifications",
                column: "deputy_assignment_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications",
                sql: "(type::text IN ('timesheet_submitted', 'timesheet_approved', 'timesheet_rejected')) = (timesheet_id IS NOT NULL)\nAND (type::text IN ('absence_requested', 'absence_approved', 'absence_rejected', 'absence_cancelled'))\n    = (absence_request_id IS NOT NULL)\nAND (type::text IN ('deputy_assigned', 'deputy_revoked')) = (deputy_assignment_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_deputy_assignments_created_by_id",
                table: "deputy_assignments",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_deputy_assignments_deputy_id",
                table: "deputy_assignments",
                column: "deputy_id");

            migrationBuilder.CreateIndex(
                name: "ix_deputy_assignments_principal_id",
                table: "deputy_assignments",
                column: "principal_id");

            migrationBuilder.CreateIndex(
                name: "ix_deputy_assignments_revoked_by_id",
                table: "deputy_assignments",
                column: "revoked_by_id");

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_deputy_assignments_deputy_assignment_id",
                table: "notifications",
                column: "deputy_assignment_id",
                principalTable: "deputy_assignments",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            // Hand-written: EF Core cannot express exclusion constraints, functions and triggers.

            // A principal has one deputy at a time; a revoked assignment frees its days.
            migrationBuilder.Sql("""
                ALTER TABLE deputy_assignments ADD CONSTRAINT ex_deputy_assignments_no_overlap
                    EXCLUDE USING gist (principal_id WITH =, daterange(start_date, end_date, '[]') WITH &&)
                    WHERE (revoked_at IS NULL);
                """);

            // The assignments record who could decide when: the only change allowed is revoking an
            // assignment once.
            migrationBuilder.Sql("""
                CREATE FUNCTION deputy_assignments_check() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' THEN
                        IF OLD.revoked_at IS NULL
                           AND NEW.revoked_at IS NOT NULL
                           AND (NEW.id, NEW.principal_id, NEW.deputy_id, NEW.start_date, NEW.end_date, NEW.created_by_id, NEW.created_at)
                               IS NOT DISTINCT FROM
                               (OLD.id, OLD.principal_id, OLD.deputy_id, OLD.start_date, OLD.end_date, OLD.created_by_id, OLD.created_at)
                        THEN
                            RETURN NEW;
                        END IF;
                    END IF;

                    RAISE EXCEPTION 'A deputy assignment cannot be changed or deleted; it can only be revoked, once.'
                        USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_deputy_assignments_fixed';
                END;
                $$;

                CREATE TRIGGER trg_deputy_assignments_check
                    BEFORE UPDATE OR DELETE ON deputy_assignments
                    FOR EACH ROW EXECUTE FUNCTION deputy_assignments_check();

                CREATE TRIGGER trg_deputy_assignments_no_truncate
                    BEFORE TRUNCATE ON deputy_assignments
                    FOR EACH STATEMENT EXECUTE FUNCTION deputy_assignments_check();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The deputy notifications reference the assignments; they are deleted with the type below.
            migrationBuilder.DropForeignKey(
                name: "fk_notifications_deputy_assignments_deputy_assignment_id",
                table: "notifications");

            // Dropping the table drops its triggers and the exclusion constraint.
            migrationBuilder.DropTable(
                name: "deputy_assignments");

            migrationBuilder.Sql("DROP FUNCTION deputy_assignments_check();");

            migrationBuilder.DropIndex(
                name: "ix_notifications_deputy_assignment_id",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "deputy_assignment_id",
                table: "notifications");

            // PostgreSQL cannot remove values from an enum type, so notification_type is created
            // again without them (the deputy notifications go first).
            migrationBuilder.Sql("""
                DELETE FROM notifications WHERE starts_with(type::text, 'deputy_');
                ALTER TYPE notification_type RENAME TO notification_type_old;
                CREATE TYPE notification_type AS ENUM (
                    'absence_approved', 'absence_cancelled', 'absence_rejected', 'absence_requested',
                    'timesheet_approved', 'timesheet_rejected', 'timesheet_submitted');
                ALTER TABLE notifications ALTER COLUMN type TYPE notification_type USING type::text::notification_type;
                DROP TYPE notification_type_old;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications",
                sql: "(type::text IN ('timesheet_submitted', 'timesheet_approved', 'timesheet_rejected')) = (timesheet_id IS NOT NULL)\nAND (type::text IN ('absence_requested', 'absence_approved', 'absence_rejected', 'absence_cancelled'))\n    = (absence_request_id IS NOT NULL)");
        }
    }
}
