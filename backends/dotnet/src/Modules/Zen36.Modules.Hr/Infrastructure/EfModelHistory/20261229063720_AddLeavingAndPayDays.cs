using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Hr.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261229063720_AddLeavingAndPayDays : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_payroll_runs_period",
            schema: "hr",
            table: "payroll_runs");

        migrationBuilder.AddColumn<decimal>(
            name: "absent_days",
            schema: "hr",
            table: "payslips",
            type: "numeric(7,2)",
            precision: 7,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "full_basic",
            schema: "hr",
            table: "payslips",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "not_employed_days",
            schema: "hr",
            table: "payslips",
            type: "numeric(7,2)",
            precision: 7,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "unpaid_leave_days",
            schema: "hr",
            table: "payslips",
            type: "numeric(7,2)",
            precision: 7,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "working_days",
            schema: "hr",
            table: "payslips",
            type: "numeric(7,2)",
            precision: 7,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<Guid>(
            name: "departure_id",
            schema: "hr",
            table: "payroll_runs",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "by_days_paid",
            schema: "hr",
            table: "pay_items",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "has_given_notice",
            schema: "hr",
            table: "employees",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "clearance_checks",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                area = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clearance_checks", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "departures",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                notice_on = table.Column<DateOnly>(type: "date", nullable: false),
                last_day = table.Column<DateOnly>(type: "date", nullable: false),
                hold_from = table.Column<DateOnly>(type: "date", nullable: true),
                note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                cleared_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cleared_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                withdrawn_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                withdrawn_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                withdraw_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_departures", x => x.id);
                table.CheckConstraint("ck_departures_dates", "last_day >= notice_on AND (hold_from IS NULL OR (EXTRACT(DAY FROM hold_from) = 1 AND hold_from <= last_day))");
                table.ForeignKey(
                    name: "fk_departures_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clearance_items",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                departure_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                area = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                decided_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clearance_items", x => x.id);
                table.CheckConstraint("ck_clearance_items_amount", "(state = 'Charged') = (amount > 0) AND amount >= 0");
                table.ForeignKey(
                    name: "fk_clearance_items_departure_departure_id",
                    column: x => x.departure_id,
                    principalSchema: "hr",
                    principalTable: "departures",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_payroll_runs_departure_id_period",
            schema: "hr",
            table: "payroll_runs",
            columns: new[] { "departure_id", "period" },
            unique: true,
            filter: "status <> 'Rejected' AND departure_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_payroll_runs_period",
            schema: "hr",
            table: "payroll_runs",
            column: "period",
            unique: true,
            filter: "status <> 'Rejected' AND departure_id IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_clearance_items_departure_id_line_no",
            schema: "hr",
            table: "clearance_items",
            columns: new[] { "departure_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_departures_employee_id",
            schema: "hr",
            table: "departures",
            column: "employee_id",
            unique: true,
            filter: "withdrawn_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_departures_number",
            schema: "hr",
            table: "departures",
            column: "number",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_payroll_runs_departures_departure_id",
            schema: "hr",
            table: "payroll_runs",
            column: "departure_id",
            principalSchema: "hr",
            principalTable: "departures",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_payroll_runs_departures_departure_id",
            schema: "hr",
            table: "payroll_runs");

        migrationBuilder.DropTable(
            name: "clearance_checks",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "clearance_items",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "departures",
            schema: "hr");

        migrationBuilder.DropIndex(
            name: "ix_payroll_runs_departure_id_period",
            schema: "hr",
            table: "payroll_runs");

        migrationBuilder.DropIndex(
            name: "ix_payroll_runs_period",
            schema: "hr",
            table: "payroll_runs");

        migrationBuilder.DropColumn(
            name: "absent_days",
            schema: "hr",
            table: "payslips");

        migrationBuilder.DropColumn(
            name: "full_basic",
            schema: "hr",
            table: "payslips");

        migrationBuilder.DropColumn(
            name: "not_employed_days",
            schema: "hr",
            table: "payslips");

        migrationBuilder.DropColumn(
            name: "unpaid_leave_days",
            schema: "hr",
            table: "payslips");

        migrationBuilder.DropColumn(
            name: "working_days",
            schema: "hr",
            table: "payslips");

        migrationBuilder.DropColumn(
            name: "departure_id",
            schema: "hr",
            table: "payroll_runs");

        migrationBuilder.DropColumn(
            name: "by_days_paid",
            schema: "hr",
            table: "pay_items");

        migrationBuilder.DropColumn(
            name: "has_given_notice",
            schema: "hr",
            table: "employees");

        migrationBuilder.CreateIndex(
            name: "ix_payroll_runs_period",
            schema: "hr",
            table: "payroll_runs",
            column: "period",
            unique: true,
            filter: "status <> 'Rejected'");
    }
}
