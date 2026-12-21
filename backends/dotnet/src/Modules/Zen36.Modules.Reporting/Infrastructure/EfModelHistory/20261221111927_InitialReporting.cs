using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Reporting.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221111927_InitialReporting : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "rpt");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "rpt",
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
            name: "report_runs",
            schema: "rpt",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                report_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                format = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                parameters_json = table.Column<string>(type: "jsonb", nullable: false),
                schedule_id = table.Column<Guid>(type: "uuid", nullable: true),
                requested_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                row_count = table.Column<int>(type: "integer", nullable: false),
                error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                size_bytes = table.Column<int>(type: "integer", nullable: false),
                sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: true),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_report_runs", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "report_schedules",
            schema: "rpt",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                report_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                format = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                parameters_json = table.Column<string>(type: "jsonb", nullable: false),
                frequency = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                time_of_day_utc = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                day_of_week = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                day_of_month = table.Column<int>(type: "integer", nullable: true),
                owner = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                next_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_report_schedules", x => x.id);
                table.CheckConstraint("ck_report_schedules_day", "(frequency <> 'Weekly' OR day_of_week IS NOT NULL) AND (frequency <> 'Monthly' OR day_of_month BETWEEN 1 AND 28)");
            });

        migrationBuilder.CreateTable(
            name: "report_files",
            schema: "rpt",
            columns: table => new
            {
                run_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_report_files", x => x.run_id);
                table.ForeignKey(
                    name: "fk_report_files_runs_run_id",
                    column: x => x.run_id,
                    principalSchema: "rpt",
                    principalTable: "report_runs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "rpt",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "rpt",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_report_runs_report_code_started_at",
            schema: "rpt",
            table: "report_runs",
            columns: new[] { "report_code", "started_at" });

        migrationBuilder.CreateIndex(
            name: "ix_report_runs_requested_by_started_at",
            schema: "rpt",
            table: "report_runs",
            columns: new[] { "requested_by", "started_at" });

        migrationBuilder.CreateIndex(
            name: "ix_report_runs_schedule_id",
            schema: "rpt",
            table: "report_runs",
            column: "schedule_id");

        migrationBuilder.CreateIndex(
            name: "ix_report_schedules_is_active_next_run_at",
            schema: "rpt",
            table: "report_schedules",
            columns: new[] { "is_active", "next_run_at" });

        migrationBuilder.CreateIndex(
            name: "ix_report_schedules_owner",
            schema: "rpt",
            table: "report_schedules",
            column: "owner");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "rpt");

        migrationBuilder.DropTable(
            name: "report_files",
            schema: "rpt");

        migrationBuilder.DropTable(
            name: "report_schedules",
            schema: "rpt");

        migrationBuilder.DropTable(
            name: "report_runs",
            schema: "rpt");
    }
}
