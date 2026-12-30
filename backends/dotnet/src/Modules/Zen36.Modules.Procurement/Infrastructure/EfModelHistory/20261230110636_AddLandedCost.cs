using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Procurement.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230110636_AddLandedCost : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "landed_costs",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                warehouse_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                in_stock = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                stock_document_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                posted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                posting_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                table.PrimaryKey("pk_landed_costs", x => x.id);
                table.CheckConstraint("ck_landed_costs_amounts", "total > 0 AND (posted_at IS NULL OR (in_stock >= 0 AND in_stock <= total))");
            });

        migrationBuilder.CreateTable(
            name: "landed_cost_items",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                landed_cost_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_weight = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: true),
                share = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_landed_cost_items", x => x.id);
                table.CheckConstraint("ck_landed_cost_items_amounts", "quantity > 0 AND value >= 0 AND share >= 0");
                table.ForeignKey(
                    name: "fk_landed_cost_items_landed_costs_landed_cost_id",
                    column: x => x.landed_cost_id,
                    principalSchema: "proc",
                    principalTable: "landed_costs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "landed_cost_lines",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                landed_cost_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                basis = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_landed_cost_lines", x => x.id);
                table.CheckConstraint("ck_landed_cost_lines_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_landed_cost_lines_landed_costs_landed_cost_id",
                    column: x => x.landed_cost_id,
                    principalSchema: "proc",
                    principalTable: "landed_costs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "landed_cost_receipts",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                landed_cost_id = table.Column<Guid>(type: "uuid", nullable: false),
                receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                receipt_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_landed_cost_receipts", x => x.id);
                table.ForeignKey(
                    name: "fk_landed_cost_receipts_goods_receipts_receipt_id",
                    column: x => x.receipt_id,
                    principalSchema: "proc",
                    principalTable: "goods_receipts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_landed_cost_receipts_landed_costs_landed_cost_id",
                    column: x => x.landed_cost_id,
                    principalSchema: "proc",
                    principalTable: "landed_costs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_landed_cost_items_landed_cost_id_item_code",
            schema: "proc",
            table: "landed_cost_items",
            columns: new[] { "landed_cost_id", "item_code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_landed_cost_lines_landed_cost_id_line_no",
            schema: "proc",
            table: "landed_cost_lines",
            columns: new[] { "landed_cost_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_landed_cost_receipts_landed_cost_id_receipt_id",
            schema: "proc",
            table: "landed_cost_receipts",
            columns: new[] { "landed_cost_id", "receipt_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_landed_cost_receipts_receipt_id",
            schema: "proc",
            table: "landed_cost_receipts",
            column: "receipt_id");

        migrationBuilder.CreateIndex(
            name: "ix_landed_costs_number",
            schema: "proc",
            table: "landed_costs",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "landed_cost_items",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "landed_cost_lines",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "landed_cost_receipts",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "landed_costs",
            schema: "proc");
    }
}
