using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Procurement.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231052508_AddShipments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "shipment_id",
            schema: "proc",
            table: "goods_receipts",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "shipment_number",
            schema: "proc",
            table: "goods_receipts",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "shipments",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                carrier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                transport_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                containers = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                port = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                agent = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                declaration_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                entry_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                departed_on = table.Column<DateOnly>(type: "date", nullable: true),
                expected_on = table.Column<DateOnly>(type: "date", nullable: true),
                arrived_on = table.Column<DateOnly>(type: "date", nullable: true),
                free_until = table.Column<DateOnly>(type: "date", nullable: true),
                cleared_on = table.Column<DateOnly>(type: "date", nullable: true),
                closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                closed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                revision = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shipments", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "shipment_costs",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                shipment_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                basis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shipment_costs", x => x.id);
                table.CheckConstraint("ck_shipment_costs_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_shipment_costs_shipments_shipment_id",
                    column: x => x.shipment_id,
                    principalSchema: "proc",
                    principalTable: "shipments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "shipment_orders",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                shipment_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shipment_orders", x => x.id);
                table.ForeignKey(
                    name: "fk_shipment_orders_purchase_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "proc",
                    principalTable: "purchase_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_shipment_orders_shipments_shipment_id",
                    column: x => x.shipment_id,
                    principalSchema: "proc",
                    principalTable: "shipments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "shipment_papers",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                shipment_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                received_on = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shipment_papers", x => x.id);
                table.ForeignKey(
                    name: "fk_shipment_papers_shipments_shipment_id",
                    column: x => x.shipment_id,
                    principalSchema: "proc",
                    principalTable: "shipments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_goods_receipts_shipment_id",
            schema: "proc",
            table: "goods_receipts",
            column: "shipment_id");

        migrationBuilder.CreateIndex(
            name: "ix_shipment_costs_shipment_id_line_no",
            schema: "proc",
            table: "shipment_costs",
            columns: new[] { "shipment_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_shipment_orders_order_id",
            schema: "proc",
            table: "shipment_orders",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_shipment_orders_shipment_id_order_id",
            schema: "proc",
            table: "shipment_orders",
            columns: new[] { "shipment_id", "order_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_shipment_papers_shipment_id_line_no",
            schema: "proc",
            table: "shipment_papers",
            columns: new[] { "shipment_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_shipments_number",
            schema: "proc",
            table: "shipments",
            column: "number",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_goods_receipts_shipments_shipment_id",
            schema: "proc",
            table: "goods_receipts",
            column: "shipment_id",
            principalSchema: "proc",
            principalTable: "shipments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_goods_receipts_shipments_shipment_id",
            schema: "proc",
            table: "goods_receipts");

        migrationBuilder.DropTable(
            name: "shipment_costs",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "shipment_orders",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "shipment_papers",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "shipments",
            schema: "proc");

        migrationBuilder.DropIndex(
            name: "ix_goods_receipts_shipment_id",
            schema: "proc",
            table: "goods_receipts");

        migrationBuilder.DropColumn(
            name: "shipment_id",
            schema: "proc",
            table: "goods_receipts");

        migrationBuilder.DropColumn(
            name: "shipment_number",
            schema: "proc",
            table: "goods_receipts");
    }
}
