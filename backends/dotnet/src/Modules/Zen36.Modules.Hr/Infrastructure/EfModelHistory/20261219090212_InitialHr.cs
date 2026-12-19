using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Hr.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219090212_InitialHr : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "hr");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                changed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                old_values = table.Column<string>(type: "jsonb", nullable: true),
                new_values = table.Column<string>(type: "jsonb", nullable: true),
                trace_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_log", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "document_counters",
            schema: "hr",
            columns: table => new
            {
                series = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                last_number = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_document_counters", x => x.series);
            });

        migrationBuilder.CreateTable(
            name: "employees",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                department = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                job_title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                hire_date = table.Column<DateOnly>(type: "date", nullable: false),
                exit_date = table.Column<DateOnly>(type: "date", nullable: true),
                basic_salary = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employees", x => x.id);
                table.CheckConstraint("ck_employees_values", "basic_salary >= 0 AND (exit_date IS NULL OR exit_date >= hire_date)");
            });

        migrationBuilder.CreateTable(
            name: "pay_items",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                basis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                taxable = table.Column<bool>(type: "boolean", nullable: false),
                reduces_taxable = table.Column<bool>(type: "boolean", nullable: false),
                applies_to_all = table.Column<bool>(type: "boolean", nullable: false),
                sequence = table.Column<int>(type: "integer", nullable: false),
                expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                liability_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pay_items", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "payroll_runs",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                period = table.Column<DateOnly>(type: "date", nullable: false),
                pay_date = table.Column<DateOnly>(type: "date", nullable: false),
                gross_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                deductions_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                employer_cost_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                net_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                posting_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payroll_runs", x => x.id);
                table.CheckConstraint("ck_payroll_runs_dates", "EXTRACT(DAY FROM period) = 1 AND pay_date >= period");
            });

        migrationBuilder.CreateTable(
            name: "employee_pay_items",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                pay_item_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_pay_items", x => x.id);
                table.ForeignKey(
                    name: "fk_employee_pay_items_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "pay_item_rates",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                pay_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                rate = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: true),
                cap = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                relief = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pay_item_rates", x => x.id);
                table.CheckConstraint("ck_pay_item_rates_values", "(rate IS NULL OR rate BETWEEN 0 AND 100) AND (cap IS NULL OR cap >= 0) AND (relief IS NULL OR relief >= 0)");
                table.ForeignKey(
                    name: "fk_pay_item_rates_pay_items_pay_item_id",
                    column: x => x.pay_item_id,
                    principalSchema: "hr",
                    principalTable: "pay_items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "payslips",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                run_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                basic = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                gross = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                taxable = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                deductions = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                employer_cost = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payslips", x => x.id);
                table.CheckConstraint("ck_payslips_net", "net = gross - deductions AND net >= 0");
                table.ForeignKey(
                    name: "fk_payslips_payroll_runs_run_id",
                    column: x => x.run_id,
                    principalSchema: "hr",
                    principalTable: "payroll_runs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "pay_item_bands",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                rate_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                from_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                rate = table.Column<decimal>(type: "numeric(9,4)", precision: 9, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pay_item_bands", x => x.id);
                table.CheckConstraint("ck_pay_item_bands_values", "from_amount >= 0 AND rate BETWEEN 0 AND 100");
                table.ForeignKey(
                    name: "fk_pay_item_bands_pay_item_rates_rate_id",
                    column: x => x.rate_id,
                    principalSchema: "hr",
                    principalTable: "pay_item_rates",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "payslip_lines",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                payslip_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                pay_item_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                pay_item_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                liability_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payslip_lines", x => x.id);
                table.CheckConstraint("ck_payslip_lines_amount", "amount >= 0");
                table.ForeignKey(
                    name: "fk_payslip_lines_payslips_payslip_id",
                    column: x => x.payslip_id,
                    principalSchema: "hr",
                    principalTable: "payslips",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "hr",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "hr",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_employee_pay_items_employee_id_pay_item_code",
            schema: "hr",
            table: "employee_pay_items",
            columns: new[] { "employee_id", "pay_item_code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_employees_code",
            schema: "hr",
            table: "employees",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_pay_item_bands_rate_id_line_no",
            schema: "hr",
            table: "pay_item_bands",
            columns: new[] { "rate_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_pay_item_rates_pay_item_id_effective_from",
            schema: "hr",
            table: "pay_item_rates",
            columns: new[] { "pay_item_id", "effective_from" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_pay_items_code",
            schema: "hr",
            table: "pay_items",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payroll_runs_number",
            schema: "hr",
            table: "payroll_runs",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payroll_runs_period",
            schema: "hr",
            table: "payroll_runs",
            column: "period",
            unique: true,
            filter: "status <> 'Rejected'");

        migrationBuilder.CreateIndex(
            name: "ix_payslip_lines_payslip_id_line_no",
            schema: "hr",
            table: "payslip_lines",
            columns: new[] { "payslip_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payslips_employee_id",
            schema: "hr",
            table: "payslips",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_payslips_run_id_employee_id",
            schema: "hr",
            table: "payslips",
            columns: new[] { "run_id", "employee_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "employee_pay_items",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "pay_item_bands",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "payslip_lines",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "employees",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "pay_item_rates",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "payslips",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "pay_items",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "payroll_runs",
            schema: "hr");
    }
}
