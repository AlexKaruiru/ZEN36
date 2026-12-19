using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.FixedAssets.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219075706_AssetAdjustmentsAndTransfers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "rebase_accumulated",
            schema: "fa",
            table: "assets",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<DateOnly>(
            name: "rebase_month",
            schema: "fa",
            table: "assets",
            type: "date",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "adjustments",
            schema: "fa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                contra_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                table.PrimaryKey("pk_adjustments", x => x.id);
                table.CheckConstraint("ck_adjustments_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_adjustments_assets_asset_id",
                    column: x => x.asset_id,
                    principalSchema: "fa",
                    principalTable: "assets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "transfers",
            schema: "fa",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                to_location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_transfers", x => x.id);
                table.ForeignKey(
                    name: "fk_transfers_assets_asset_id",
                    column: x => x.asset_id,
                    principalSchema: "fa",
                    principalTable: "assets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_adjustments_asset_id",
            schema: "fa",
            table: "adjustments",
            column: "asset_id");

        migrationBuilder.CreateIndex(
            name: "ix_adjustments_number",
            schema: "fa",
            table: "adjustments",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_transfers_asset_id_date",
            schema: "fa",
            table: "transfers",
            columns: new[] { "asset_id", "date" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "adjustments",
            schema: "fa");

        migrationBuilder.DropTable(
            name: "transfers",
            schema: "fa");

        migrationBuilder.DropColumn(
            name: "rebase_accumulated",
            schema: "fa",
            table: "assets");

        migrationBuilder.DropColumn(
            name: "rebase_month",
            schema: "fa",
            table: "assets");
    }
}
