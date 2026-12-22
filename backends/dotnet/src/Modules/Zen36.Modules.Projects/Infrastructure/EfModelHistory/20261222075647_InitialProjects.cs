using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Projects.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261222075647_InitialProjects : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "prj");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "prj",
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
            name: "projects",
            schema: "prj",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                manager = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                customer_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                branch = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                billing = table.Column<int>(type: "integer", nullable: false),
                contract_value = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                income_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                tax_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_projects", x => x.id);
                table.CheckConstraint("ck_projects_contract", "contract_value >= 0 AND (end_date IS NULL OR end_date >= start_date)");
            });

        migrationBuilder.CreateTable(
            name: "invoices",
            schema: "prj",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                sequence = table.Column<int>(type: "integer", nullable: false),
                reference = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                invoice_date = table.Column<DateOnly>(type: "date", nullable: false),
                up_to = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoices", x => x.id);
                table.CheckConstraint("ck_invoices_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_invoices_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "prj",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "members",
            schema: "prj",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                role = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                cost_rate = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                bill_rate = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_members", x => x.id);
                table.CheckConstraint("ck_members_rates", "cost_rate >= 0 AND bill_rate >= 0");
                table.ForeignKey(
                    name: "fk_members_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "prj",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "milestones",
            schema: "prj",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                sequence = table.Column<int>(type: "integer", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                due_date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                reached_on = table.Column<DateOnly>(type: "date", nullable: true),
                invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_milestones", x => x.id);
                table.CheckConstraint("ck_milestones_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_milestones_project_project_id",
                    column: x => x.project_id,
                    principalSchema: "prj",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tasks",
            schema: "prj",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                budget_hours = table.Column<decimal>(type: "numeric(9,2)", precision: 9, scale: 2, nullable: false),
                budget_cost = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                is_closed = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tasks", x => x.id);
                table.CheckConstraint("ck_tasks_budget", "budget_hours >= 0 AND budget_cost >= 0");
                table.ForeignKey(
                    name: "fk_tasks_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "prj",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "costs",
            schema: "prj",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                task_id = table.Column<Guid>(type: "uuid", nullable: false),
                cost_date = table.Column<DateOnly>(type: "date", nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                billable = table.Column<bool>(type: "boolean", nullable: false),
                bill_amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                source = table.Column<int>(type: "integer", nullable: false),
                source_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_costs", x => x.id);
                table.CheckConstraint("ck_costs_bill", "amount <> 0 AND (billable OR bill_amount = 0)");
                table.ForeignKey(
                    name: "fk_costs_project_task_task_id",
                    column: x => x.task_id,
                    principalSchema: "prj",
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_costs_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "prj",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "time_entries",
            schema: "prj",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<Guid>(type: "uuid", nullable: false),
                task_id = table.Column<Guid>(type: "uuid", nullable: false),
                person = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                work_date = table.Column<DateOnly>(type: "date", nullable: false),
                hours = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                billable = table.Column<bool>(type: "boolean", nullable: false),
                cost_rate = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                bill_rate = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                approved_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                reject_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_time_entries", x => x.id);
                table.CheckConstraint("ck_time_entries_hours", "hours > 0 AND hours <= 24 AND cost_rate >= 0 AND bill_rate >= 0");
                table.ForeignKey(
                    name: "fk_time_entries_projects_project_id",
                    column: x => x.project_id,
                    principalSchema: "prj",
                    principalTable: "projects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_time_entries_tasks_task_id",
                    column: x => x.task_id,
                    principalSchema: "prj",
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "prj",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "prj",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_costs_project_id_cost_date",
            schema: "prj",
            table: "costs",
            columns: new[] { "project_id", "cost_date" });

        migrationBuilder.CreateIndex(
            name: "ix_costs_source_key",
            schema: "prj",
            table: "costs",
            column: "source_key",
            unique: true,
            filter: "source_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_costs_task_id",
            schema: "prj",
            table: "costs",
            column: "task_id");

        migrationBuilder.CreateIndex(
            name: "ix_invoices_project_id_sequence",
            schema: "prj",
            table: "invoices",
            columns: new[] { "project_id", "sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_invoices_reference",
            schema: "prj",
            table: "invoices",
            column: "reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_members_project_id_user_name",
            schema: "prj",
            table: "members",
            columns: new[] { "project_id", "user_name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_milestones_project_id_sequence",
            schema: "prj",
            table: "milestones",
            columns: new[] { "project_id", "sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_projects_code",
            schema: "prj",
            table: "projects",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_projects_manager",
            schema: "prj",
            table: "projects",
            column: "manager");

        migrationBuilder.CreateIndex(
            name: "ix_tasks_project_id_code",
            schema: "prj",
            table: "tasks",
            columns: new[] { "project_id", "code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_time_entries_person_work_date",
            schema: "prj",
            table: "time_entries",
            columns: new[] { "person", "work_date" });

        migrationBuilder.CreateIndex(
            name: "ix_time_entries_project_id_status",
            schema: "prj",
            table: "time_entries",
            columns: new[] { "project_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_time_entries_task_id",
            schema: "prj",
            table: "time_entries",
            column: "task_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "prj");

        migrationBuilder.DropTable(
            name: "costs",
            schema: "prj");

        migrationBuilder.DropTable(
            name: "invoices",
            schema: "prj");

        migrationBuilder.DropTable(
            name: "members",
            schema: "prj");

        migrationBuilder.DropTable(
            name: "milestones",
            schema: "prj");

        migrationBuilder.DropTable(
            name: "time_entries",
            schema: "prj");

        migrationBuilder.DropTable(
            name: "tasks",
            schema: "prj");

        migrationBuilder.DropTable(
            name: "projects",
            schema: "prj");
    }
}
