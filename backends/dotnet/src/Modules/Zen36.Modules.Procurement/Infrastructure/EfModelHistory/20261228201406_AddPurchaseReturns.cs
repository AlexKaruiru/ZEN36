using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Procurement.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228201406_AddPurchaseReturns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines");

        migrationBuilder.AddColumn<decimal>(
            name: "returned",
            schema: "proc",
            table: "purchase_order_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateTable(
            name: "purchase_returns",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                receipt_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                invoice_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                debit_note_id = table.Column<Guid>(type: "uuid", nullable: true),
                debit_note_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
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
                table.PrimaryKey("pk_purchase_returns", x => x.id);
                table.ForeignKey(
                    name: "fk_purchase_returns_goods_receipts_receipt_id",
                    column: x => x.receipt_id,
                    principalSchema: "proc",
                    principalTable: "goods_receipts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_purchase_returns_invoices_invoice_id",
                    column: x => x.invoice_id,
                    principalSchema: "proc",
                    principalTable: "supplier_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_purchase_returns_purchase_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "proc",
                    principalTable: "purchase_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "purchase_return_lines",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                return_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_purchase_return_lines", x => x.id);
                table.CheckConstraint("ck_purchase_return_lines_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "fk_purchase_return_lines_purchase_returns_return_id",
                    column: x => x.return_id,
                    principalSchema: "proc",
                    principalTable: "purchase_returns",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= received");

        migrationBuilder.CreateIndex(
            name: "ix_purchase_return_lines_return_id_order_line_no",
            schema: "proc",
            table: "purchase_return_lines",
            columns: new[] { "return_id", "order_line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_purchase_returns_invoice_id",
            schema: "proc",
            table: "purchase_returns",
            column: "invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_purchase_returns_number",
            schema: "proc",
            table: "purchase_returns",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_purchase_returns_order_id",
            schema: "proc",
            table: "purchase_returns",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_purchase_returns_receipt_id",
            schema: "proc",
            table: "purchase_returns",
            column: "receipt_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "purchase_return_lines",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "purchase_returns",
            schema: "proc");

        migrationBuilder.DropCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines");

        migrationBuilder.DropColumn(
            name: "returned",
            schema: "proc",
            table: "purchase_order_lines");

        migrationBuilder.AddCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND invoiced <= received");
    }
}
