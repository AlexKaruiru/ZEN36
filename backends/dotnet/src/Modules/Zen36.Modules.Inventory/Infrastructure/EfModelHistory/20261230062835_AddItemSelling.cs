using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230062835_AddItemSelling : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "group_code",
            schema: "inv",
            table: "items",
            type: "character varying(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "price",
            schema: "inv",
            table: "items",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "tax_code",
            schema: "inv",
            table: "items",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "item_barcodes",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                pack = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_item_barcodes", x => x.id);
                table.ForeignKey(
                    name: "fk_item_barcodes_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "item_groups",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_item_groups", x => x.id);
                table.UniqueConstraint("ak_item_groups_code", x => x.code);
            });

        migrationBuilder.CreateTable(
            name: "item_packs",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                price = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_item_packs", x => x.id);
                table.CheckConstraint("ck_item_packs_amounts", "quantity > 0 AND (price IS NULL OR price > 0)");
                table.ForeignKey(
                    name: "fk_item_packs_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_items_group_code",
            schema: "inv",
            table: "items",
            column: "group_code");

        migrationBuilder.AddCheckConstraint(
            name: "ck_items_price",
            schema: "inv",
            table: "items",
            sql: "price IS NULL OR price > 0");

        migrationBuilder.CreateIndex(
            name: "ix_item_barcodes_code",
            schema: "inv",
            table: "item_barcodes",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_item_barcodes_item_id",
            schema: "inv",
            table: "item_barcodes",
            column: "item_id");

        migrationBuilder.CreateIndex(
            name: "ix_item_packs_item_id_name",
            schema: "inv",
            table: "item_packs",
            columns: new[] { "item_id", "name" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_items_item_groups_group_code",
            schema: "inv",
            table: "items",
            column: "group_code",
            principalSchema: "inv",
            principalTable: "item_groups",
            principalColumn: "code",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_items_item_groups_group_code",
            schema: "inv",
            table: "items");

        migrationBuilder.DropTable(
            name: "item_barcodes",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "item_groups",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "item_packs",
            schema: "inv");

        migrationBuilder.DropIndex(
            name: "ix_items_group_code",
            schema: "inv",
            table: "items");

        migrationBuilder.DropCheckConstraint(
            name: "ck_items_price",
            schema: "inv",
            table: "items");

        migrationBuilder.DropColumn(
            name: "group_code",
            schema: "inv",
            table: "items");

        migrationBuilder.DropColumn(
            name: "price",
            schema: "inv",
            table: "items");

        migrationBuilder.DropColumn(
            name: "tax_code",
            schema: "inv",
            table: "items");
    }
}
