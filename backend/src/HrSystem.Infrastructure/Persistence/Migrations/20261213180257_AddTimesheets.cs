using System;
using HrSystem.Domain.Notifications;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTimesheets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .Annotation("Npgsql:Enum:notification_type", "timesheet_approved,timesheet_rejected,timesheet_submitted")
                .Annotation("Npgsql:Enum:project_status", "active,archived,closed")
                .Annotation("Npgsql:Enum:timesheet_status", "approved,rejected,submitted")
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .OldAnnotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .OldAnnotation("Npgsql:Enum:project_status", "active,archived,closed")
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");

            migrationBuilder.CreateTable(
                name: "timesheets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<TimesheetStatus>(type: "timesheet_status", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decision_comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timesheets", x => x.id);
                    table.CheckConstraint("ck_timesheets_decision", "(status = 'submitted' AND decided_at IS NULL AND decided_by_id IS NULL AND decision_comment IS NULL)\nOR (status = 'approved' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL AND decision_comment IS NULL)\nOR (status = 'rejected' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL\n    AND decision_comment IS NOT NULL AND btrim(decision_comment) <> '')");
                    table.CheckConstraint("ck_timesheets_not_own_decision", "decided_by_id <> employee_id");
                    table.CheckConstraint("ck_timesheets_week_start_monday", "extract(isodow FROM week_start) = 1");
                    table.ForeignKey(
                        name: "fk_timesheets_employees_decided_by_id",
                        column: x => x.decided_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_timesheets_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<NotificationType>(type: "notification_type", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timesheet_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.id);
                    table.CheckConstraint("ck_notifications_subject", "(type IN ('timesheet_submitted', 'timesheet_approved', 'timesheet_rejected')) = (timesheet_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_notifications_employees_actor_id",
                        column: x => x.actor_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_notifications_employees_recipient_id",
                        column: x => x.recipient_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_notifications_timesheets_timesheet_id",
                        column: x => x.timesheet_id,
                        principalTable: "timesheets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "timesheet_history",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    timesheet_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<TimesheetStatus>(type: "timesheet_status", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    changed_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_timesheet_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_timesheet_history_employees_changed_by_id",
                        column: x => x.changed_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_timesheet_history_timesheets_timesheet_id",
                        column: x => x.timesheet_id,
                        principalTable: "timesheets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_actor_id",
                table: "notifications",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_recipient_id_created_at",
                table: "notifications",
                columns: new[] { "recipient_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_timesheet_id",
                table: "notifications",
                column: "timesheet_id");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_unread",
                table: "notifications",
                column: "recipient_id",
                filter: "read_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_timesheet_history_changed_by_id",
                table: "timesheet_history",
                column: "changed_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_timesheet_history_timesheet_id_changed_at",
                table: "timesheet_history",
                columns: new[] { "timesheet_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_timesheets_decided_by_id",
                table: "timesheets",
                column: "decided_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_timesheets_employee_id_week_start",
                table: "timesheets",
                columns: new[] { "employee_id", "week_start" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_timesheets_submitted",
                table: "timesheets",
                column: "employee_id",
                filter: "status = 'submitted'");

            // Hand-written: EF Core cannot express functions, views and triggers.

            migrationBuilder.Sql("""
                -- Monday of the (ISO) week the date falls in.
                CREATE FUNCTION iso_week_start(day date) RETURNS date
                LANGUAGE sql IMMUTABLE PARALLEL SAFE
                RETURN day - (extract(isodow FROM day)::int - 1);

                -- Key of the advisory lock that orders submitting an employee's week against changes
                -- of that week's time entries (see the two triggers below).
                CREATE FUNCTION timesheet_lock_key(employee_id uuid, week_start date) RETURNS bigint
                LANGUAGE sql IMMUTABLE PARALLEL SAFE
                RETURN hashtextextended(employee_id::text, week_start - DATE '2000-01-01');
                """);

            // Hours worked per employee and week, e.g. for the approvers' list and reports. A running
            // timer is left out until it is stopped.
            migrationBuilder.Sql("""
                CREATE VIEW weekly_work_time AS
                SELECT employee_id,
                       iso_week_start(work_date) AS week_start,
                       count(*)::int AS entry_count,
                       sum(extract(epoch FROM ended_at - started_at))::bigint AS total_seconds
                FROM time_entries
                WHERE ended_at IS NOT NULL
                GROUP BY employee_id, iso_week_start(work_date);
                """);

            // The approval workflow: a timesheet is created as submitted; a submitted one is approved
            // or rejected; a rejected one is submitted again. Submitting locks the week's entries, so it
            // is refused while a timer that would still add time to the week is running.
            migrationBuilder.Sql("""
                CREATE FUNCTION timesheets_check_workflow() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'INSERT' THEN
                        IF NEW.status <> 'submitted' THEN
                            RAISE EXCEPTION 'A new timesheet has to be submitted, not %.', NEW.status
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_timesheets_status_transition';
                        END IF;
                    ELSIF NEW.status <> OLD.status
                          AND NOT (OLD.status = 'submitted' AND NEW.status IN ('approved', 'rejected'))
                          AND NOT (OLD.status = 'rejected' AND NEW.status = 'submitted') THEN
                        RAISE EXCEPTION 'A timesheet cannot change from % to %.', OLD.status, NEW.status
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_timesheets_status_transition';
                    END IF;

                    IF NEW.status = 'submitted' AND (TG_OP = 'INSERT' OR OLD.status <> 'submitted') THEN
                        -- Exclusive: waits for transactions that are changing the week's entries (they
                        -- hold the lock shared) and makes new ones wait until this transaction ends.
                        PERFORM pg_advisory_xact_lock(timesheet_lock_key(NEW.employee_id, NEW.week_start));

                        IF EXISTS (
                            SELECT FROM time_entries e
                            WHERE e.employee_id = NEW.employee_id
                              AND e.ended_at IS NULL
                              AND e.work_date <= NEW.week_start + 6
                        ) THEN
                            RAISE EXCEPTION 'A timesheet cannot be submitted while a timer started in or before its week is running.'
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_timesheets_no_running_timer';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER trg_timesheets_workflow
                    BEFORE INSERT OR UPDATE ON timesheets
                    FOR EACH ROW EXECUTE FUNCTION timesheets_check_workflow();
                """);

            // Every status change is recorded: who submitted, approved or rejected, when, and why.
            migrationBuilder.Sql("""
                CREATE FUNCTION timesheets_record_history() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' AND NEW.status = OLD.status THEN
                        RETURN NULL;
                    END IF;

                    INSERT INTO timesheet_history (timesheet_id, status, changed_at, changed_by_id, comment)
                    VALUES (
                        NEW.id,
                        NEW.status,
                        CASE WHEN NEW.status = 'submitted' THEN NEW.submitted_at ELSE NEW.decided_at END,
                        CASE WHEN NEW.status = 'submitted' THEN NEW.employee_id ELSE NEW.decided_by_id END,
                        NEW.decision_comment);

                    RETURN NULL;
                END;
                $$;

                CREATE TRIGGER trg_timesheets_history
                    AFTER INSERT OR UPDATE OF status ON timesheets
                    FOR EACH ROW EXECUTE FUNCTION timesheets_record_history();
                """);

            // Entries of a submitted or approved week cannot be added, changed (also moved into or out
            // of the week) or deleted; a rejected timesheet unlocks them.
            migrationBuilder.Sql("""
                CREATE FUNCTION time_entries_check_timesheet_lock() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    touched record;
                    locked_status timesheet_status;
                BEGIN
                    -- The weeks the change touches: the entry's week before the change and after it.
                    -- (OLD is null for INSERT, NEW for DELETE.)
                    FOR touched IN
                        SELECT DISTINCT v.employee_id,
                               iso_week_start((v.started_at AT TIME ZONE 'Europe/Warsaw')::date) AS week_start
                        FROM (VALUES (OLD.employee_id, OLD.started_at), (NEW.employee_id, NEW.started_at))
                             AS v(employee_id, started_at)
                        WHERE v.employee_id IS NOT NULL
                    LOOP
                        -- Shared: entry changes do not wait for each other, only for submitting the week.
                        PERFORM pg_advisory_xact_lock_shared(timesheet_lock_key(touched.employee_id, touched.week_start));

                        SELECT t.status INTO locked_status
                        FROM timesheets t
                        WHERE t.employee_id = touched.employee_id
                          AND t.week_start = touched.week_start
                          AND t.status <> 'rejected';

                        IF FOUND THEN
                            RAISE EXCEPTION 'The timesheet of the week starting % is %, so its time entries cannot be changed.',
                                    touched.week_start, locked_status
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_time_entries_timesheet_locked';
                        END IF;
                    END LOOP;

                    IF TG_OP = 'DELETE' THEN
                        RETURN OLD;
                    END IF;
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER trg_time_entries_timesheet_lock
                    BEFORE INSERT OR UPDATE OR DELETE ON time_entries
                    FOR EACH ROW EXECUTE FUNCTION time_entries_check_timesheet_lock();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Dropping the tables drops their own triggers; time_entries stays, so its trigger goes here.
            migrationBuilder.Sql("""
                DROP TRIGGER trg_time_entries_timesheet_lock ON time_entries;
                DROP FUNCTION time_entries_check_timesheet_lock();
                DROP VIEW weekly_work_time;
                """);

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "timesheet_history");

            migrationBuilder.DropTable(
                name: "timesheets");

            migrationBuilder.Sql("""
                DROP FUNCTION timesheets_check_workflow();
                DROP FUNCTION timesheets_record_history();
                DROP FUNCTION timesheet_lock_key(uuid, date);
                DROP FUNCTION iso_week_start(date);
                """);

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .Annotation("Npgsql:Enum:project_status", "active,archived,closed")
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .OldAnnotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .OldAnnotation("Npgsql:Enum:notification_type", "timesheet_approved,timesheet_rejected,timesheet_submitted")
                .OldAnnotation("Npgsql:Enum:project_status", "active,archived,closed")
                .OldAnnotation("Npgsql:Enum:timesheet_status", "approved,rejected,submitted")
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
        }
    }
}
