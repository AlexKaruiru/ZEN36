using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.FixedAssets.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261218133613_InitialFixedAssets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "fa");

        migrationBuilder.CreateTable(
            name: "asset_categories",
            schema: "fa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                useful_life_months = table.Column<int>(type: "integer", nullable: true),
                annual_rate_percent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: true),
                asset_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                accumulated_depreciation_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                depreciation_expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                disposal_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_asset_categories", x => x.id);
                table.CheckConstraint("ck_asset_categories_terms", "(method = 'StraightLine' AND useful_life_months BETWEEN 1 AND 1200 AND annual_rate_percent IS NULL) OR (method = 'ReducingBalance' AND annual_rate_percent > 0 AND annual_rate_percent <= 100 AND useful_life_months IS NULL)");
            });

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "fa",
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
            name: "depreciation_runs",
            schema: "fa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                month = table.Column<DateOnly>(type: "date", nullable: false),
                total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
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
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                posting_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_depreciation_runs", x => x.id);
                table.CheckConstraint("ck_depreciation_runs_month", "EXTRACT(DAY FROM month) = 1 AND total > 0");
            });

        migrationBuilder.CreateTable(
            name: "document_counters",
            schema: "fa",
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
            name: "assets",
            schema: "fa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                serial_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                category_id = table.Column<Guid>(type: "uuid", nullable: false),
                category_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                acquisition_date = table.Column<DateOnly>(type: "date", nullable: false),
                cost = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                residual_value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                funding_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                useful_life_months = table.Column<int>(type: "integer", nullable: true),
                annual_rate_percent = table.Column<decimal>(type: "numeric(7,4)", precision: 7, scale: 4, nullable: true),
                asset_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                accumulated_depreciation_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                depreciation_expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                disposal_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                depreciation_start_month = table.Column<DateOnly>(type: "date", nullable: false),
                opening_accumulated_depreciation = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                accumulated_depreciation = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                depreciated_to_month = table.Column<DateOnly>(type: "date", nullable: true),
                disposed_on = table.Column<DateOnly>(type: "date", nullable: true),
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
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                posting_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_assets", x => x.id);
                table.CheckConstraint("ck_assets_amounts", "cost > 0 AND residual_value >= 0 AND residual_value < cost AND accumulated_depreciation >= 0 AND accumulated_depreciation <= cost - residual_value");
                table.CheckConstraint("ck_assets_start", "EXTRACT(DAY FROM depreciation_start_month) = 1");
                table.ForeignKey(
                    name: "fk_assets_asset_categories_category_id",
                    column: x => x.category_id,
                    principalSchema: "fa",
                    principalTable: "asset_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "depreciation_run_lines",
            schema: "fa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                run_id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                accumulated_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_depreciation_run_lines", x => x.id);
                table.CheckConstraint("ck_depreciation_run_lines_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_depreciation_run_lines_assets_asset_id",
                    column: x => x.asset_id,
                    principalSchema: "fa",
                    principalTable: "assets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_depreciation_run_lines_depreciation_runs_run_id",
                    column: x => x.run_id,
                    principalSchema: "fa",
                    principalTable: "depreciation_runs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "disposals",
            schema: "fa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                disposal_date = table.Column<DateOnly>(type: "date", nullable: false),
                proceeds = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                proceeds_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                gain_or_loss = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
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
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                posting_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_disposals", x => x.id);
                table.CheckConstraint("ck_disposals_proceeds", "proceeds >= 0 AND (proceeds = 0 OR proceeds_account_code IS NOT NULL)");
                table.ForeignKey(
                    name: "fk_disposals_assets_asset_id",
                    column: x => x.asset_id,
                    principalSchema: "fa",
                    principalTable: "assets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_asset_categories_code",
            schema: "fa",
            table: "asset_categories",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_assets_category_id",
            schema: "fa",
            table: "assets",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_assets_number",
            schema: "fa",
            table: "assets",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "fa",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "fa",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_depreciation_run_lines_asset_id",
            schema: "fa",
            table: "depreciation_run_lines",
            column: "asset_id");

        migrationBuilder.CreateIndex(
            name: "ix_depreciation_run_lines_run_id_asset_id",
            schema: "fa",
            table: "depreciation_run_lines",
            columns: new[] { "run_id", "asset_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_depreciation_runs_month",
            schema: "fa",
            table: "depreciation_runs",
            column: "month",
            unique: true,
            filter: "status <> 'Rejected'");

        migrationBuilder.CreateIndex(
            name: "ix_disposals_asset_id",
            schema: "fa",
            table: "disposals",
            column: "asset_id",
            unique: true,
            filter: "status <> 'Rejected'");

        migrationBuilder.CreateIndex(
            name: "ix_disposals_number",
            schema: "fa",
            table: "disposals",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "fa");

        migrationBuilder.DropTable(
            name: "depreciation_run_lines",
            schema: "fa");

        migrationBuilder.DropTable(
            name: "disposals",
            schema: "fa");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "fa");

        migrationBuilder.DropTable(
            name: "depreciation_runs",
            schema: "fa");

        migrationBuilder.DropTable(
            name: "assets",
            schema: "fa");

        migrationBuilder.DropTable(
            name: "asset_categories",
            schema: "fa");
    }
}
