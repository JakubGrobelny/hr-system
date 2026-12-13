using System;
using HrSystem.Domain.Absences;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAbsences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications");

            // notification_type gets its new values below, by hand: the Down method has to remove
            // them again, which the generated statements cannot do.
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .Annotation("Npgsql:Enum:absence_request_status", "approved,cancelled,pending,rejected")
                .Annotation("Npgsql:Enum:absence_type", "annual_leave,child_care_leave,occasional_leave,on_demand_leave,sick_leave,unpaid_leave")
                .Annotation("Npgsql:Enum:notification_type", "timesheet_approved,timesheet_rejected,timesheet_submitted")
                .Annotation("Npgsql:Enum:project_status", "active,archived,closed")
                .Annotation("Npgsql:Enum:timesheet_status", "approved,rejected,submitted")
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .OldAnnotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .OldAnnotation("Npgsql:Enum:notification_type", "timesheet_approved,timesheet_rejected,timesheet_submitted")
                .OldAnnotation("Npgsql:Enum:project_status", "active,archived,closed")
                .OldAnnotation("Npgsql:Enum:timesheet_status", "approved,rejected,submitted")
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");

            // New enum values cannot be used in the transaction that adds them, so the CHECK
            // constraint ck_notifications_subject below compares the type as text.
            migrationBuilder.Sql("""
                ALTER TYPE notification_type ADD VALUE 'absence_approved';
                ALTER TYPE notification_type ADD VALUE 'absence_cancelled';
                ALTER TYPE notification_type ADD VALUE 'absence_rejected';
                ALTER TYPE notification_type ADD VALUE 'absence_requested';
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "absence_request_id",
                table: "notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_first_job",
                table: "employees",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "prior_seniority_months",
                table: "employees",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "absence_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<AbsenceType>(type: "absence_type", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    working_days = table.Column<int>(type: "integer", nullable: false),
                    comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    status = table.Column<AbsenceRequestStatus>(type: "absence_request_status", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decision_comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_absence_requests", x => x.id);
                    table.CheckConstraint("ck_absence_requests_decision", "(status = 'pending' AND decided_at IS NULL AND decided_by_id IS NULL\n    AND decision_comment IS NULL AND cancelled_at IS NULL)\nOR (status = 'approved' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL\n    AND decision_comment IS NULL AND cancelled_at IS NULL)\nOR (status = 'rejected' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL\n    AND decision_comment IS NOT NULL AND btrim(decision_comment) <> '' AND cancelled_at IS NULL)\nOR (status = 'cancelled' AND cancelled_at IS NOT NULL AND decision_comment IS NULL\n    AND (decided_at IS NULL) = (decided_by_id IS NULL))");
                    table.CheckConstraint("ck_absence_requests_not_own_decision", "decided_by_id <> employee_id");
                    table.CheckConstraint("ck_absence_requests_period", "start_date <= end_date AND extract(year FROM start_date) = extract(year FROM end_date)");
                    table.CheckConstraint("ck_absence_requests_working_days", "working_days BETWEEN 1 AND end_date - start_date + 1");
                    table.ForeignKey(
                        name: "fk_absence_requests_employees_decided_by_id",
                        column: x => x.decided_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_absence_requests_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leave_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    days = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leave_adjustments", x => x.id);
                    table.CheckConstraint("ck_leave_adjustments_days", "days <> 0 AND abs(days) <= 100");
                    table.CheckConstraint("ck_leave_adjustments_reason", "btrim(reason) <> ''");
                    table.ForeignKey(
                        name: "fk_leave_adjustments_employees_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leave_adjustments_employees_employee_id",
                        column: x => x.employee_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_absence_request_id",
                table: "notifications",
                column: "absence_request_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications",
                sql: "(type::text IN ('timesheet_submitted', 'timesheet_approved', 'timesheet_rejected')) = (timesheet_id IS NOT NULL)\nAND (type::text IN ('absence_requested', 'absence_approved', 'absence_rejected', 'absence_cancelled'))\n    = (absence_request_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_prior_seniority",
                table: "employees",
                sql: "prior_seniority_months BETWEEN 0 AND 600");

            migrationBuilder.CreateIndex(
                name: "ix_absence_requests_decided_by_id",
                table: "absence_requests",
                column: "decided_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_absence_requests_employee_id_start_date",
                table: "absence_requests",
                columns: new[] { "employee_id", "start_date" });

            migrationBuilder.CreateIndex(
                name: "ix_absence_requests_pending",
                table: "absence_requests",
                column: "employee_id",
                filter: "status = 'pending'");

            migrationBuilder.CreateIndex(
                name: "ix_leave_adjustments_created_by_id",
                table: "leave_adjustments",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_leave_adjustments_employee_id_year",
                table: "leave_adjustments",
                columns: new[] { "employee_id", "year" });

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_absence_requests_absence_request_id",
                table: "notifications",
                column: "absence_request_id",
                principalTable: "absence_requests",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            // Hand-written: EF Core cannot express exclusion constraints, functions and triggers.

            // An employee's pending and approved absences do not overlap; rejected and cancelled
            // requests free their days.
            migrationBuilder.Sql("""
                ALTER TABLE absence_requests ADD CONSTRAINT ex_absence_requests_no_overlap
                    EXCLUDE USING gist (employee_id WITH =, daterange(start_date, end_date, '[]') WITH &&)
                    WHERE (status IN ('pending', 'approved'));
                """);

            // The application takes this lock before it checks the leave left and saves a request,
            // so two requests submitted at once cannot together use more leave than is left. It is
            // taken before the settlement period locks of the trigger below.
            migrationBuilder.Sql("""
                CREATE FUNCTION leave_balance_lock_key(employee_id uuid, year int) RETURNS bigint
                LANGUAGE sql IMMUTABLE PARALLEL SAFE
                RETURN hashtextextended('leave_balance:' || employee_id::text, year);
                """);

            // The workflow: a request is created pending; a pending one is approved, rejected or
            // cancelled; an approved one can still be cancelled. Its employee, type and period never
            // change. Requests touching a closed settlement period cannot change at all.
            migrationBuilder.Sql("""
                CREATE FUNCTION absence_requests_check() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    request absence_requests;
                    period_month date;
                BEGIN
                    IF TG_OP = 'INSERT' THEN
                        IF NEW.status <> 'pending' THEN
                            RAISE EXCEPTION 'A new absence request has to be pending, not %.', NEW.status
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_absence_requests_status_transition';
                        END IF;
                    ELSIF TG_OP = 'UPDATE' THEN
                        IF (NEW.employee_id, NEW.type, NEW.start_date, NEW.end_date, NEW.working_days)
                           IS DISTINCT FROM (OLD.employee_id, OLD.type, OLD.start_date, OLD.end_date, OLD.working_days) THEN
                            RAISE EXCEPTION 'The employee, type and period of an absence request cannot change.'
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_absence_requests_fixed';
                        END IF;

                        IF NEW.status <> OLD.status
                           AND NOT (OLD.status = 'pending' AND NEW.status IN ('approved', 'rejected', 'cancelled'))
                           AND NOT (OLD.status = 'approved' AND NEW.status = 'cancelled') THEN
                            RAISE EXCEPTION 'An absence request cannot change from % to %.', OLD.status, NEW.status
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_absence_requests_status_transition';
                        END IF;
                    END IF;

                    IF TG_OP = 'DELETE' THEN
                        request := OLD;
                    ELSE
                        request := NEW;
                    END IF;

                    -- The months of the absence, in ascending order like every other lock taker.
                    FOR period_month IN
                        SELECT generate_series(month_start(request.start_date), month_start(request.end_date), interval '1 month')::date
                    LOOP
                        IF settlement_period_closed(period_month) THEN
                            RAISE EXCEPTION 'The settlement period % is closed, so its absences cannot change.', to_char(period_month, 'YYYY-MM')
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_absence_requests_period_closed';
                        END IF;
                    END LOOP;

                    IF TG_OP = 'DELETE' THEN
                        RETURN OLD;
                    END IF;
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER trg_absence_requests_check
                    BEFORE INSERT OR UPDATE OR DELETE ON absence_requests
                    FOR EACH ROW EXECUTE FUNCTION absence_requests_check();
                """);

            // Corrections of the leave are an audit trail: a wrong one is reversed by another.
            migrationBuilder.Sql("""
                CREATE FUNCTION leave_adjustments_append_only() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Leave corrections cannot be changed or deleted; enter a reverse correction instead.'
                        USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_leave_adjustments_append_only';
                END;
                $$;

                CREATE TRIGGER trg_leave_adjustments_append_only
                    BEFORE UPDATE OR DELETE ON leave_adjustments
                    FOR EACH ROW EXECUTE FUNCTION leave_adjustments_append_only();

                CREATE TRIGGER trg_leave_adjustments_no_truncate
                    BEFORE TRUNCATE ON leave_adjustments
                    FOR EACH STATEMENT EXECUTE FUNCTION leave_adjustments_append_only();
                """);

            // The check of AddSettlementPeriods, plus: closing also waits for the decisions on the
            // period's absence requests.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION closed_periods_check() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    period_month date;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'A closed settlement period cannot be changed, reopened or deleted.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_closed_periods_final';
                    END IF;

                    -- Exclusive: waits for transactions changing the period's entries, timesheets or
                    -- absences (they hold the lock shared), and makes new ones wait until it is closed.
                    FOR period_month IN
                        SELECT generate_series(NEW.start_date, NEW.end_date, interval '1 month')::date
                    LOOP
                        PERFORM pg_advisory_xact_lock(settlement_period_lock_key(month_start(period_month)));
                    END LOOP;

                    -- Stopping a timer adds entries to the days it ran on.
                    IF EXISTS (SELECT FROM time_entries e WHERE e.ended_at IS NULL AND e.work_date <= NEW.end_date) THEN
                        RAISE EXCEPTION 'A timer started in or before the period is still running.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_closed_periods_no_running_timer';
                    END IF;

                    -- A timesheet or an absence request waiting for a decision would never get one.
                    IF EXISTS (
                        SELECT FROM timesheets t
                        WHERE t.status = 'submitted'
                          AND t.week_start <= NEW.end_date
                          AND t.week_start + 6 >= NEW.start_date
                    ) THEN
                        RAISE EXCEPTION 'A timesheet of the period waits for a decision.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_closed_periods_no_pending_timesheet';
                    END IF;

                    IF EXISTS (
                        SELECT FROM absence_requests r
                        WHERE r.status = 'pending'
                          AND r.start_date <= NEW.end_date
                          AND r.end_date >= NEW.start_date
                    ) THEN
                        RAISE EXCEPTION 'An absence request of the period waits for a decision.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_closed_periods_no_pending_absence';
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The check as AddSettlementPeriods created it.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION closed_periods_check() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    period_month date;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        RAISE EXCEPTION 'A closed settlement period cannot be changed, reopened or deleted.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_closed_periods_final';
                    END IF;

                    -- Exclusive: waits for transactions changing the period's entries or timesheets (they
                    -- hold the lock shared), and makes new ones wait until the period is closed.
                    FOR period_month IN
                        SELECT generate_series(NEW.start_date, NEW.end_date, interval '1 month')::date
                    LOOP
                        PERFORM pg_advisory_xact_lock(settlement_period_lock_key(month_start(period_month)));
                    END LOOP;

                    -- Stopping a timer adds entries to the days it ran on.
                    IF EXISTS (SELECT FROM time_entries e WHERE e.ended_at IS NULL AND e.work_date <= NEW.end_date) THEN
                        RAISE EXCEPTION 'A timer started in or before the period is still running.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_closed_periods_no_running_timer';
                    END IF;

                    -- A timesheet waiting for a decision would never get one.
                    IF EXISTS (
                        SELECT FROM timesheets t
                        WHERE t.status = 'submitted'
                          AND t.week_start <= NEW.end_date
                          AND t.week_start + 6 >= NEW.start_date
                    ) THEN
                        RAISE EXCEPTION 'A timesheet of the period waits for a decision.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_closed_periods_no_pending_timesheet';
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_notifications_absence_requests_absence_request_id",
                table: "notifications");

            // Dropping the tables drops their triggers and the exclusion constraint.
            migrationBuilder.DropTable(
                name: "absence_requests");

            migrationBuilder.DropTable(
                name: "leave_adjustments");

            migrationBuilder.Sql("""
                DROP FUNCTION absence_requests_check();
                DROP FUNCTION leave_adjustments_append_only();
                DROP FUNCTION leave_balance_lock_key(uuid, int);
                """);

            migrationBuilder.DropIndex(
                name: "ix_notifications_absence_request_id",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_prior_seniority",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "absence_request_id",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "is_first_job",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "prior_seniority_months",
                table: "employees");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .Annotation("Npgsql:Enum:notification_type", "timesheet_approved,timesheet_rejected,timesheet_submitted")
                .Annotation("Npgsql:Enum:project_status", "active,archived,closed")
                .Annotation("Npgsql:Enum:timesheet_status", "approved,rejected,submitted")
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .OldAnnotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .OldAnnotation("Npgsql:Enum:absence_request_status", "approved,cancelled,pending,rejected")
                .OldAnnotation("Npgsql:Enum:absence_type", "annual_leave,child_care_leave,occasional_leave,on_demand_leave,sick_leave,unpaid_leave")
                .OldAnnotation("Npgsql:Enum:notification_type", "timesheet_approved,timesheet_rejected,timesheet_submitted")
                .OldAnnotation("Npgsql:Enum:project_status", "active,archived,closed")
                .OldAnnotation("Npgsql:Enum:timesheet_status", "approved,rejected,submitted")
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");

            // PostgreSQL cannot remove values from an enum type, so notification_type is created
            // again without them (the absence notifications go first).
            migrationBuilder.Sql("""
                DELETE FROM notifications WHERE starts_with(type::text, 'absence_');
                ALTER TYPE notification_type RENAME TO notification_type_old;
                CREATE TYPE notification_type AS ENUM ('timesheet_approved', 'timesheet_rejected', 'timesheet_submitted');
                ALTER TABLE notifications ALTER COLUMN type TYPE notification_type USING type::text::notification_type;
                DROP TYPE notification_type_old;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_notifications_subject",
                table: "notifications",
                sql: "(type IN ('timesheet_submitted', 'timesheet_approved', 'timesheet_rejected')) = (timesheet_id IS NOT NULL)");
        }
    }
}
