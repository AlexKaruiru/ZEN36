using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Hr.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230081915_AddContractsAndSuspensions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "suspended_days",
            schema: "hr",
            table: "payslips",
            type: "numeric(7,2)",
            precision: 7,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "previous_code",
            schema: "hr",
            table: "employees",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "staff_contracts",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                ends_on = table.Column<DateOnly>(type: "date", nullable: true),
                probation_ends_on = table.Column<DateOnly>(type: "date", nullable: true),
                confirmed_on = table.Column<DateOnly>(type: "date", nullable: true),
                confirmed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                cancel_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_staff_contracts", x => x.id);
                table.CheckConstraint("ck_staff_contracts_dates", "(ends_on IS NULL) = (kind = 'Permanent') AND (ends_on IS NULL OR ends_on >= starts_on) AND (probation_ends_on IS NULL OR probation_ends_on >= starts_on)");
                table.ForeignKey(
                    name: "fk_staff_contracts_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "suspensions",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                from_date = table.Column<DateOnly>(type: "date", nullable: false),
                expected_until = table.Column<DateOnly>(type: "date", nullable: true),
                pay_percent = table.Column<int>(type: "integer", nullable: false),
                close_sign_in = table.Column<bool>(type: "boolean", nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                ended_on = table.Column<DateOnly>(type: "date", nullable: true),
                outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                end_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ended_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                cancel_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_suspensions", x => x.id);
                table.CheckConstraint("ck_suspensions_values", "pay_percent BETWEEN 0 AND 100 AND (ended_on IS NULL OR ended_on >= from_date) AND (ended_on IS NULL) = (outcome IS NULL)");
                table.ForeignKey(
                    name: "fk_suspensions_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_employees_previous_code",
            schema: "hr",
            table: "employees",
            column: "previous_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_staff_contracts_employee_id_starts_on",
            schema: "hr",
            table: "staff_contracts",
            columns: new[] { "employee_id", "starts_on" },
            unique: true,
            filter: "cancelled_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_staff_contracts_number",
            schema: "hr",
            table: "staff_contracts",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_suspensions_employee_id",
            schema: "hr",
            table: "suspensions",
            column: "employee_id",
            unique: true,
            filter: "ended_on IS NULL AND cancelled_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_suspensions_number",
            schema: "hr",
            table: "suspensions",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "staff_contracts",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "suspensions",
            schema: "hr");

        migrationBuilder.DropIndex(
            name: "ix_employees_previous_code",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "suspended_days",
            schema: "hr",
            table: "payslips");

        migrationBuilder.DropColumn(
            name: "previous_code",
            schema: "hr",
            table: "employees");
    }
}
