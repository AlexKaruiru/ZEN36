using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Sales.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228194850_AddSalesReturns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sales_order_lines_quantities",
            schema: "sales",
            table: "sales_order_lines");

        migrationBuilder.AddColumn<decimal>(
            name: "returned",
            schema: "sales",
            table: "sales_order_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateTable(
            name: "sales_returns",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                delivery_id = table.Column<Guid>(type: "uuid", nullable: false),
                delivery_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                invoice_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                credit_note_id = table.Column<Guid>(type: "uuid", nullable: true),
                credit_note_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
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
                table.PrimaryKey("pk_sales_returns", x => x.id);
                table.ForeignKey(
                    name: "fk_sales_returns_deliveries_delivery_id",
                    column: x => x.delivery_id,
                    principalSchema: "sales",
                    principalTable: "deliveries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_sales_returns_sales_invoices_invoice_id",
                    column: x => x.invoice_id,
                    principalSchema: "sales",
                    principalTable: "sales_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_sales_returns_sales_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "sales",
                    principalTable: "sales_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sales_return_lines",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                return_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                to_stock = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sales_return_lines", x => x.id);
                table.CheckConstraint("ck_sales_return_lines_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "fk_sales_return_lines_sales_returns_return_id",
                    column: x => x.return_id,
                    principalSchema: "sales",
                    principalTable: "sales_returns",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_sales_order_lines_quantities",
            schema: "sales",
            table: "sales_order_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND delivered >= 0 AND delivered <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= delivered");

        migrationBuilder.CreateIndex(
            name: "ix_sales_return_lines_return_id_order_line_no",
            schema: "sales",
            table: "sales_return_lines",
            columns: new[] { "return_id", "order_line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_returns_delivery_id",
            schema: "sales",
            table: "sales_returns",
            column: "delivery_id");

        migrationBuilder.CreateIndex(
            name: "ix_sales_returns_invoice_id",
            schema: "sales",
            table: "sales_returns",
            column: "invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_sales_returns_number",
            schema: "sales",
            table: "sales_returns",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_returns_order_id",
            schema: "sales",
            table: "sales_returns",
            column: "order_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "sales_return_lines",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "sales_returns",
            schema: "sales");

        migrationBuilder.DropCheckConstraint(
            name: "ck_sales_order_lines_quantities",
            schema: "sales",
            table: "sales_order_lines");

        migrationBuilder.DropColumn(
            name: "returned",
            schema: "sales",
            table: "sales_order_lines");

        migrationBuilder.AddCheckConstraint(
            name: "ck_sales_order_lines_quantities",
            schema: "sales",
            table: "sales_order_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND delivered >= 0 AND delivered <= quantity AND invoiced >= 0 AND invoiced <= delivered");
    }
}
