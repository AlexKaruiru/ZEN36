using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Banking.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261222082050_InitialBanking : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "bnk");

        migrationBuilder.CreateTable(
            name: "access_requests",
            schema: "bnk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                reason = table.Column<int>(type: "integer", nullable: false),
                staff_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                core_branch_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                roles = table.Column<string>(type: "character varying(700)", maxLength: 700, nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                requested_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                approved_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                attempts = table.Column<int>(type: "integer", nullable: false),
                last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                core_user_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_access_requests", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "bnk",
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
            name: "branch_maps",
            schema: "bnk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                org_unit_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                core_branch_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_branch_maps", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "core_users",
            schema: "bnk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                staff_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                core_user_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                core_branch_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                roles = table.Column<string>(type: "character varying(700)", maxLength: 700, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                disabled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_core_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "gl_batches",
            schema: "bnk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                business_date = table.Column<DateOnly>(type: "date", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                journal_number = table.Column<long>(type: "bigint", nullable: true),
                posted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_gl_batches", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "gl_maps",
            schema: "bnk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                core_account = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_gl_maps", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "role_maps",
            schema: "bnk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                job_title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                department = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                roles = table.Column<string>(type: "character varying(700)", maxLength: 700, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_role_maps", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "gl_lines",
            schema: "bnk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                core_account = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                debit = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                credit = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_gl_lines", x => x.id);
                table.CheckConstraint("ck_gl_lines_amounts", "debit >= 0 AND credit >= 0 AND debit + credit > 0");
                table.ForeignKey(
                    name: "fk_gl_lines_gl_batches_batch_id",
                    column: x => x.batch_id,
                    principalSchema: "bnk",
                    principalTable: "gl_batches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_access_requests_number",
            schema: "bnk",
            table: "access_requests",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_access_requests_status_created_at",
            schema: "bnk",
            table: "access_requests",
            columns: new[] { "status", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ux_access_requests_one_open",
            schema: "bnk",
            table: "access_requests",
            column: "staff_code",
            unique: true,
            filter: "status IN (1, 2, 4)");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "bnk",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "bnk",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_branch_maps_org_unit_code",
            schema: "bnk",
            table: "branch_maps",
            column: "org_unit_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_core_users_core_user_id",
            schema: "bnk",
            table: "core_users",
            column: "core_user_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_core_users_staff_code",
            schema: "bnk",
            table: "core_users",
            column: "staff_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_gl_batches_business_date",
            schema: "bnk",
            table: "gl_batches",
            column: "business_date",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_gl_lines_batch_id_core_account",
            schema: "bnk",
            table: "gl_lines",
            columns: new[] { "batch_id", "core_account" });

        migrationBuilder.CreateIndex(
            name: "ix_gl_maps_core_account",
            schema: "bnk",
            table: "gl_maps",
            column: "core_account",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_role_maps_job_title_department",
            schema: "bnk",
            table: "role_maps",
            columns: new[] { "job_title", "department" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "access_requests",
            schema: "bnk");

        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "bnk");

        migrationBuilder.DropTable(
            name: "branch_maps",
            schema: "bnk");

        migrationBuilder.DropTable(
            name: "core_users",
            schema: "bnk");

        migrationBuilder.DropTable(
            name: "gl_lines",
            schema: "bnk");

        migrationBuilder.DropTable(
            name: "gl_maps",
            schema: "bnk");

        migrationBuilder.DropTable(
            name: "role_maps",
            schema: "bnk");

        migrationBuilder.DropTable(
            name: "gl_batches",
            schema: "bnk");
    }
}
