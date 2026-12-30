using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230071657_AddBatches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "party",
            schema: "inv",
            table: "stock_documents",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "reverses_id",
            schema: "inv",
            table: "stock_documents",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "tracks_batches",
            schema: "inv",
            table: "items",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "stock_batches",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                expiry_date = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_batches", x => x.id);
                table.ForeignKey(
                    name: "fk_stock_batches_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "stock_document_line_batches",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                line_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_document_line_batches", x => x.id);
                table.CheckConstraint("ck_stock_document_line_batches_quantity", "quantity >= 0");
                table.ForeignKey(
                    name: "fk_stock_document_line_batches_stock_document_lines_line_id",
                    column: x => x.line_id,
                    principalSchema: "inv",
                    principalTable: "stock_document_lines",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "batch_balances",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_batch_balances", x => x.id);
                table.CheckConstraint("ck_batch_balances_not_negative", "quantity >= 0");
                table.ForeignKey(
                    name: "fk_batch_balances_batches_batch_id",
                    column: x => x.batch_id,
                    principalSchema: "inv",
                    principalTable: "stock_batches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_batch_balances_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_batch_balances_warehouses_warehouse_id",
                    column: x => x.warehouse_id,
                    principalSchema: "inv",
                    principalTable: "warehouses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "batch_moves",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                document_id = table.Column<Guid>(type: "uuid", nullable: false),
                batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_batch_moves", x => x.id);
                table.CheckConstraint("ck_batch_moves_quantity", "quantity <> 0");
                table.ForeignKey(
                    name: "fk_batch_moves_batches_batch_id",
                    column: x => x.batch_id,
                    principalSchema: "inv",
                    principalTable: "stock_batches",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_batch_moves_documents_document_id",
                    column: x => x.document_id,
                    principalSchema: "inv",
                    principalTable: "stock_documents",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_batch_moves_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_batch_moves_warehouses_warehouse_id",
                    column: x => x.warehouse_id,
                    principalSchema: "inv",
                    principalTable: "warehouses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_stock_documents_reverses_id",
            schema: "inv",
            table: "stock_documents",
            column: "reverses_id",
            filter: "reverses_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_batch_balances_batch_id_warehouse_id",
            schema: "inv",
            table: "batch_balances",
            columns: new[] { "batch_id", "warehouse_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_batch_balances_item_id",
            schema: "inv",
            table: "batch_balances",
            column: "item_id");

        migrationBuilder.CreateIndex(
            name: "ix_batch_balances_warehouse_id_item_id",
            schema: "inv",
            table: "batch_balances",
            columns: new[] { "warehouse_id", "item_id" });

        migrationBuilder.CreateIndex(
            name: "ix_batch_moves_batch_id_date",
            schema: "inv",
            table: "batch_moves",
            columns: new[] { "batch_id", "date" });

        migrationBuilder.CreateIndex(
            name: "ix_batch_moves_document_id",
            schema: "inv",
            table: "batch_moves",
            column: "document_id");

        migrationBuilder.CreateIndex(
            name: "ix_batch_moves_item_id",
            schema: "inv",
            table: "batch_moves",
            column: "item_id");

        migrationBuilder.CreateIndex(
            name: "ix_batch_moves_warehouse_id",
            schema: "inv",
            table: "batch_moves",
            column: "warehouse_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_batches_expiry_date",
            schema: "inv",
            table: "stock_batches",
            column: "expiry_date");

        migrationBuilder.CreateIndex(
            name: "ix_stock_batches_item_id_code",
            schema: "inv",
            table: "stock_batches",
            columns: new[] { "item_id", "code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_stock_document_line_batches_line_id_code",
            schema: "inv",
            table: "stock_document_line_batches",
            columns: new[] { "line_id", "code" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_stock_documents_stock_documents_reverses_id",
            schema: "inv",
            table: "stock_documents",
            column: "reverses_id",
            principalSchema: "inv",
            principalTable: "stock_documents",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_stock_documents_stock_documents_reverses_id",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropTable(
            name: "batch_balances",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "batch_moves",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "stock_document_line_batches",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "stock_batches",
            schema: "inv");

        migrationBuilder.DropIndex(
            name: "ix_stock_documents_reverses_id",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropColumn(
            name: "party",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropColumn(
            name: "reverses_id",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropColumn(
            name: "tracks_batches",
            schema: "inv",
            table: "items");
    }
}
