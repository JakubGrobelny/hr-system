using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSettlementPeriods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "closed_periods",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_by_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_closed_periods", x => x.id);
                    table.CheckConstraint("ck_closed_periods_calendar_month", "extract(day FROM start_date) = 1 AND end_date = (start_date + interval '1 month' - interval '1 day')::date");
                    table.ForeignKey(
                        name: "fk_closed_periods_employees_closed_by_id",
                        column: x => x.closed_by_id,
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_closed_periods_closed_by_id",
                table: "closed_periods",
                column: "closed_by_id");

            // Hand-written: EF Core cannot express exclusion constraints, functions and triggers.

            // Closed periods do not overlap. Its GiST index also answers "is this day closed?".
            migrationBuilder.Sql("""
                ALTER TABLE closed_periods ADD CONSTRAINT ex_closed_periods_no_overlap
                    EXCLUDE USING gist (daterange(start_date, end_date, '[]') WITH &&);
                """);

            migrationBuilder.Sql("""
                -- The first day of the month the date falls in.
                CREATE FUNCTION month_start(d date) RETURNS date
                LANGUAGE sql IMMUTABLE PARALLEL SAFE
                RETURN d - (extract(day FROM d)::int - 1);

                -- Key of the advisory lock that orders closing a month against changes of its time
                -- entries and timesheets.
                CREATE FUNCTION settlement_period_lock_key(first_day date) RETURNS bigint
                LANGUAGE sql IMMUTABLE PARALLEL SAFE
                RETURN hashtextextended('settlement_period', first_day - DATE '2000-01-01');

                -- Whether the day lies in a closed settlement period. It takes the month's lock shared
                -- first: closing the month then waits for the caller's transaction, and the caller waits
                -- for a closing in progress and sees its result. Callers lock months before timesheet
                -- weeks and months in ascending order, so the locks cannot deadlock.
                CREATE FUNCTION settlement_period_closed(d date) RETURNS boolean
                LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM pg_advisory_xact_lock_shared(settlement_period_lock_key(month_start(d)));
                    RETURN EXISTS (SELECT FROM closed_periods p WHERE daterange(p.start_date, p.end_date, '[]') @> d);
                END;
                $$;
                """);

            // Closing is final, and waits until nothing of the period is unfinished.
            migrationBuilder.Sql("""
                CREATE FUNCTION closed_periods_check() RETURNS trigger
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

                CREATE TRIGGER trg_closed_periods_check
                    BEFORE INSERT OR UPDATE OR DELETE ON closed_periods
                    FOR EACH ROW EXECUTE FUNCTION closed_periods_check();

                CREATE TRIGGER trg_closed_periods_no_truncate
                    BEFORE TRUNCATE ON closed_periods
                    FOR EACH STATEMENT EXECUTE FUNCTION closed_periods_check();
                """);

            // Time entries of a closed period cannot be added, changed (also moved into or out of the
            // period) or deleted. Named so that it runs before the other BEFORE triggers on time_entries
            // (alphabetical order): months are locked before timesheet weeks.
            migrationBuilder.Sql("""
                CREATE FUNCTION time_entries_check_closed_period() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    touched_day date;
                BEGIN
                    -- The entry's day before the change and after it (OLD is null for INSERT, NEW for
                    -- DELETE), in ascending order.
                    FOR touched_day IN
                        SELECT DISTINCT (v.started_at AT TIME ZONE 'Europe/Warsaw')::date AS d
                        FROM (VALUES (OLD.started_at), (NEW.started_at)) AS v(started_at)
                        WHERE v.started_at IS NOT NULL
                        ORDER BY d
                    LOOP
                        IF settlement_period_closed(touched_day) THEN
                            RAISE EXCEPTION 'The settlement period of % is closed, so its time entries cannot be changed.', touched_day
                                USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_time_entries_period_closed';
                        END IF;
                    END LOOP;

                    IF TG_OP = 'DELETE' THEN
                        RETURN OLD;
                    END IF;
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER trg_time_entries_closed_period
                    BEFORE INSERT OR UPDATE OR DELETE ON time_entries
                    FOR EACH ROW EXECUTE FUNCTION time_entries_check_closed_period();
                """);

            // The workflow of AddTimesheets, plus: a timesheet whose week lies entirely in closed
            // settlement periods cannot change any more.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION timesheets_check_workflow() RETURNS trigger
                LANGUAGE plpgsql AS $$
                DECLARE
                    first_day_closed boolean;
                    last_day_closed boolean;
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

                    -- The months are locked before the week below: the order every lock taker follows.
                    first_day_closed := settlement_period_closed(NEW.week_start);
                    last_day_closed := settlement_period_closed(NEW.week_start + 6);
                    IF first_day_closed AND last_day_closed THEN
                        RAISE EXCEPTION 'The week starting % lies in closed settlement periods, so its timesheet cannot change.', NEW.week_start
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_timesheets_period_closed';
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
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The workflow as AddTimesheets created it; time_entries stays, so its trigger goes here.
            migrationBuilder.Sql("""
                DROP TRIGGER trg_time_entries_closed_period ON time_entries;
                DROP FUNCTION time_entries_check_closed_period();

                CREATE OR REPLACE FUNCTION timesheets_check_workflow() RETURNS trigger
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
                """);

            migrationBuilder.DropTable(
                name: "closed_periods");

            migrationBuilder.Sql("""
                DROP FUNCTION closed_periods_check();
                DROP FUNCTION settlement_period_closed(date);
                DROP FUNCTION settlement_period_lock_key(date);
                DROP FUNCTION month_start(date);
                """);
        }
    }
}
