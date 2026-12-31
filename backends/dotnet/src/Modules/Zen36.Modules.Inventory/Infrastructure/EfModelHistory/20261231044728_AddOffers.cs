using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231044728_AddOffers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddUniqueConstraint(
            name: "ak_items_code",
            schema: "inv",
            table: "items",
            column: "code");

        migrationBuilder.CreateTable(
            name: "offers",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                quantity = table.Column<int>(type: "integer", nullable: true),
                free_quantity = table.Column<int>(type: "integer", nullable: true),
                first_day = table.Column<DateOnly>(type: "date", nullable: false),
                last_day = table.Column<DateOnly>(type: "date", nullable: false),
                days_mask = table.Column<int>(type: "integer", nullable: false),
                from_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                to_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                stopped_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                stopped_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                maker = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_offers", x => x.id);
                table.CheckConstraint("ck_offers_quantities", "(kind = 'BuyGet') = (free_quantity IS NOT NULL) AND (kind IN ('PercentOff', 'AmountOff') OR quantity IS NOT NULL) AND (quantity IS NULL OR quantity > 0) AND (free_quantity IS NULL OR free_quantity > 0)");
                table.CheckConstraint("ck_offers_stopped", "(stopped_at IS NULL) = (stopped_by IS NULL)");
                table.CheckConstraint("ck_offers_time", "last_day >= first_day AND days_mask BETWEEN 1 AND 127 AND (from_time IS NULL OR to_time IS NULL OR to_time > from_time)");
                table.CheckConstraint("ck_offers_value", "value > 0 AND (kind IN ('AmountOff', 'SetPrice') OR value <= 100)");
            });

        migrationBuilder.CreateTable(
            name: "offer_scopes",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                offer_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                group_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_offer_scopes", x => x.id);
                table.CheckConstraint("ck_offer_scopes_one", "(item_code IS NULL) <> (group_code IS NULL)");
                table.ForeignKey(
                    name: "fk_offer_scopes_item_groups_group_code",
                    column: x => x.group_code,
                    principalSchema: "inv",
                    principalTable: "item_groups",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_offer_scopes_items_item_code",
                    column: x => x.item_code,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_offer_scopes_offers_offer_id",
                    column: x => x.offer_id,
                    principalSchema: "inv",
                    principalTable: "offers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_offer_scopes_group_code",
            schema: "inv",
            table: "offer_scopes",
            column: "group_code");

        migrationBuilder.CreateIndex(
            name: "ix_offer_scopes_item_code",
            schema: "inv",
            table: "offer_scopes",
            column: "item_code");

        migrationBuilder.CreateIndex(
            name: "ix_offer_scopes_offer_id_group_code",
            schema: "inv",
            table: "offer_scopes",
            columns: new[] { "offer_id", "group_code" },
            unique: true,
            filter: "group_code IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_offer_scopes_offer_id_item_code",
            schema: "inv",
            table: "offer_scopes",
            columns: new[] { "offer_id", "item_code" },
            unique: true,
            filter: "item_code IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_offers_code",
            schema: "inv",
            table: "offers",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_offers_last_day",
            schema: "inv",
            table: "offers",
            column: "last_day");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "offer_scopes",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "offers",
            schema: "inv");

        migrationBuilder.DropUniqueConstraint(
            name: "ak_items_code",
            schema: "inv",
            table: "items");
    }
}
