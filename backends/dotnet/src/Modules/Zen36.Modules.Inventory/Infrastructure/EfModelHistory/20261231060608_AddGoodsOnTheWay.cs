using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231060608_AddGoodsOnTheWay : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_document_line_batches_quantity",
            schema: "inv",
            table: "stock_document_line_batches");

        migrationBuilder.AddColumn<bool>(
            name: "is_transit",
            schema: "inv",
            table: "warehouses",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "transit_warehouse_id",
            schema: "inv",
            table: "stock_documents",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "missing",
            schema: "inv",
            table: "stock_document_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "missing",
            schema: "inv",
            table: "stock_document_line_batches",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateIndex(
            name: "ix_warehouses_is_transit",
            schema: "inv",
            table: "warehouses",
            column: "is_transit",
            unique: true,
            filter: "is_transit");

        migrationBuilder.CreateIndex(
            name: "ix_stock_documents_transit_warehouse_id",
            schema: "inv",
            table: "stock_documents",
            column: "transit_warehouse_id",
            filter: "transit_warehouse_id IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_documents_transit",
            schema: "inv",
            table: "stock_documents",
            sql: "(transit_warehouse_id IS NULL OR kind IN ('Transfer', 'Arrival')) AND (kind <> 'Arrival' OR (transit_warehouse_id IS NOT NULL AND reverses_id IS NOT NULL))");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines",
            sql: "quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0) AND (added_cost IS NULL OR added_cost >= 0) AND missing >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_document_line_batches_quantity",
            schema: "inv",
            table: "stock_document_line_batches",
            sql: "quantity >= 0 AND missing >= 0");

        migrationBuilder.AddForeignKey(
            name: "fk_stock_documents_warehouses_transit_warehouse_id",
            schema: "inv",
            table: "stock_documents",
            column: "transit_warehouse_id",
            principalSchema: "inv",
            principalTable: "warehouses",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_stock_documents_warehouses_transit_warehouse_id",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropIndex(
            name: "ix_warehouses_is_transit",
            schema: "inv",
            table: "warehouses");

        migrationBuilder.DropIndex(
            name: "ix_stock_documents_transit_warehouse_id",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_documents_transit",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_document_line_batches_quantity",
            schema: "inv",
            table: "stock_document_line_batches");

        migrationBuilder.DropColumn(
            name: "is_transit",
            schema: "inv",
            table: "warehouses");

        migrationBuilder.DropColumn(
            name: "transit_warehouse_id",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropColumn(
            name: "missing",
            schema: "inv",
            table: "stock_document_lines");

        migrationBuilder.DropColumn(
            name: "missing",
            schema: "inv",
            table: "stock_document_line_batches");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines",
            sql: "quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0) AND (added_cost IS NULL OR added_cost >= 0)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_document_line_batches_quantity",
            schema: "inv",
            table: "stock_document_line_batches",
            sql: "quantity >= 0");
    }
}
