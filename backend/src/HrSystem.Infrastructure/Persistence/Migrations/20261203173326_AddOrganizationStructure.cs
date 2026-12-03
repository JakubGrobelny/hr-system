using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HrSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_active",
                table: "employees");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.AddColumn<DateOnly>(
                name: "employment_end_date",
                table: "employees",
                type: "date",
                nullable: true);

            // Existing employees: the closest known approximation of the hire date is the day
            // their profile was created. HR can correct it afterwards.
            migrationBuilder.AddColumn<DateOnly>(
                name: "hire_date",
                table: "employees",
                type: "date",
                nullable: true);

            migrationBuilder.Sql("UPDATE employees SET hire_date = (created_at AT TIME ZONE 'Europe/Warsaw')::date;");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "hire_date",
                table: "employees",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "manager_id",
                table: "employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "position_id",
                table: "employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "team_id",
                table: "employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "positions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "case_insensitive"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_positions", x => x.id);
                    table.CheckConstraint("ck_positions_name_not_blank", "btrim(name) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "teams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "case_insensitive"),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teams", x => x.id);
                    table.CheckConstraint("ck_teams_name_not_blank", "btrim(name) <> ''");
                });

            migrationBuilder.CreateIndex(
                name: "ix_employees_manager_id",
                table: "employees",
                column: "manager_id");

            migrationBuilder.CreateIndex(
                name: "ix_employees_position_id",
                table: "employees",
                column: "position_id");

            migrationBuilder.CreateIndex(
                name: "ix_employees_team_id",
                table: "employees",
                column: "team_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_employment_period",
                table: "employees",
                sql: "employment_end_date IS NULL OR employment_end_date >= hire_date");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employees_manager_not_self",
                table: "employees",
                sql: "manager_id <> id");

            migrationBuilder.CreateIndex(
                name: "ix_positions_name",
                table: "positions",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_teams_name",
                table: "teams",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_employees_employees_manager_id",
                table: "employees",
                column: "manager_id",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_employees_positions_position_id",
                table: "employees",
                column: "position_id",
                principalTable: "positions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_employees_teams_team_id",
                table: "employees",
                column: "team_id",
                principalTable: "teams",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // A cycle in the reporting chain (A reports to B, B reports to A) spans several rows,
            // so a CHECK constraint cannot express it. The trigger walks up the chain from the new
            // manager with a recursive query and rejects the change if it reaches the employee.
            // Self-reporting is left to ck_employees_manager_not_self.
            migrationBuilder.Sql("""
                CREATE FUNCTION employees_check_manager_hierarchy() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    -- Serializes changes of the hierarchy. Otherwise two concurrent transactions
                    -- (A -> B and B -> A) could each pass the check and create a cycle together.
                    PERFORM pg_advisory_xact_lock(hashtext('employees.manager_id'));

                    IF EXISTS (
                        WITH RECURSIVE chain AS (
                            SELECT NEW.manager_id AS id
                            UNION
                            SELECT e.manager_id
                            FROM employees e
                            JOIN chain c ON e.id = c.id
                            WHERE e.manager_id IS NOT NULL
                        )
                        SELECT 1 FROM chain WHERE id = NEW.id
                    ) THEN
                        RAISE EXCEPTION 'Employee % cannot report to %: the reporting chain would contain a cycle.',
                            NEW.id, NEW.manager_id
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ck_employees_manager_hierarchy';
                    END IF;

                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER trg_employees_manager_hierarchy
                    BEFORE INSERT OR UPDATE OF manager_id ON employees
                    FOR EACH ROW
                    WHEN (NEW.manager_id IS NOT NULL AND NEW.manager_id <> NEW.id)
                    EXECUTE FUNCTION employees_check_manager_hierarchy();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER trg_employees_manager_hierarchy ON employees;
                DROP FUNCTION employees_check_manager_hierarchy();
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_employees_employees_manager_id",
                table: "employees");

            migrationBuilder.DropForeignKey(
                name: "fk_employees_positions_position_id",
                table: "employees");

            migrationBuilder.DropForeignKey(
                name: "fk_employees_teams_team_id",
                table: "employees");

            migrationBuilder.DropTable(
                name: "positions");

            migrationBuilder.DropTable(
                name: "teams");

            migrationBuilder.DropIndex(
                name: "ix_employees_manager_id",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_position_id",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_team_id",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_employment_period",
                table: "employees");

            migrationBuilder.DropCheckConstraint(
                name: "ck_employees_manager_not_self",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "employment_end_date",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "hire_date",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "manager_id",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "position_id",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "team_id",
                table: "employees");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "employees",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }
    }
}
