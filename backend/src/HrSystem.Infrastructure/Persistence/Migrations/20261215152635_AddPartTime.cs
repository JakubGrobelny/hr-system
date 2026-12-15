using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Part-time work: the employee's working time fraction, and leave counted in minutes (a day of
    /// leave is 8 hours, art. 154² §2). Existing employees work full time, so their absences take 480
    /// minutes a working day and their corrections 480 minutes a day.
    /// </summary>
    public partial class AddPartTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_leave_adjustments_days",
                table: "leave_adjustments");

            migrationBuilder.RenameColumn(
                name: "days",
                table: "leave_adjustments",
                newName: "minutes");

            // Hand-written: corrections are append-only (trg_leave_adjustments_append_only), so the
            // days are converted by rewriting the column, which fires no row triggers.
            migrationBuilder.Sql("ALTER TABLE leave_adjustments ALTER COLUMN minutes TYPE integer USING minutes * 480;");

            // Existing employees work full time; new ones get the fraction from the application.
            migrationBuilder.AddColumn<int>(
                name: "working_time_denominator",
                table: "employees",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "working_time_numerator",
                table: "employees",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.Sql("""
                ALTER TABLE employees
                    ALTER COLUMN working_time_denominator DROP DEFAULT,
                    ALTER COLUMN working_time_numerator DROP DEFAULT;
                """);

            migrationBuilder.AddColumn<int>(
                name: "working_minutes",
                table: "absence_requests",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Hand-written: requests of closed settlement periods cannot be updated
            // (trg_absence_requests_check), so the minutes are filled in by rewriting the column.
            migrationBuilder.Sql("""
                ALTER TABLE absence_requests
                    ALTER COLUMN working_minutes DROP DEFAULT,
                    ALTER COLUMN working_minutes TYPE integer USING working_days * 480;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_leave_adjustments_minutes",
                table: "leave_adjustments",
                sql: "minutes <> 0 AND abs(minutes) <= 48000");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_working_time",
                table: "employees",
                sql: "working_time_denominator BETWEEN 1 AND 16\nAND working_time_numerator BETWEEN 1 AND working_time_denominator\nAND 480 * working_time_numerator % working_time_denominator = 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_absence_requests_working_minutes",
                table: "absence_requests",
                sql: "working_minutes BETWEEN working_days AND working_days * 480 AND working_minutes % greatest(working_days, 1) = 0");

            // The working time of a request is fixed like its period: what it takes from the leave
            // does not change when the employee's working time does.
            migrationBuilder.Sql(AbsenceRequestsCheck(
                "NEW.employee_id, NEW.type, NEW.start_date, NEW.end_date, NEW.working_days, NEW.working_minutes",
                "OLD.employee_id, OLD.type, OLD.start_date, OLD.end_date, OLD.working_days, OLD.working_minutes",
                "The employee, type, period and working time of an absence request cannot change."));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AbsenceRequestsCheck(
                "NEW.employee_id, NEW.type, NEW.start_date, NEW.end_date, NEW.working_days",
                "OLD.employee_id, OLD.type, OLD.start_date, OLD.end_date, OLD.working_days",
                "The employee, type and period of an absence request cannot change."));

            migrationBuilder.DropCheckConstraint(
                name: "ck_leave_adjustments_minutes",
                table: "leave_adjustments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_working_time",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_absence_requests_working_minutes",
                table: "absence_requests");

            migrationBuilder.DropColumn(
                name: "working_time_denominator",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "working_time_numerator",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "working_minutes",
                table: "absence_requests");

            // Whole days, rounded away from zero so that no correction becomes 0.
            migrationBuilder.Sql("""
                ALTER TABLE leave_adjustments ALTER COLUMN minutes TYPE integer
                    USING CASE WHEN minutes > 0 THEN (minutes + 479) / 480 ELSE (minutes - 479) / 480 END;
                """);

            migrationBuilder.RenameColumn(
                name: "minutes",
                table: "leave_adjustments",
                newName: "days");

            migrationBuilder.AddCheckConstraint(
                name: "ck_leave_adjustments_days",
                table: "leave_adjustments",
                sql: "days <> 0 AND abs(days) <= 100");
        }

        /// <summary>The function of trg_absence_requests_check (see AddAbsences) with the given fixed columns.</summary>
        private static string AbsenceRequestsCheck(string newFixed, string oldFixed, string message) => $$"""
            CREATE OR REPLACE FUNCTION absence_requests_check() RETURNS trigger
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
                    IF ({{newFixed}})
                       IS DISTINCT FROM ({{oldFixed}}) THEN
                        RAISE EXCEPTION '{{message}}'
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
            """;
    }
}
