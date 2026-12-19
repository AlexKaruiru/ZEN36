using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Sales.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219084438_InitialSales : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "sales");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "sales",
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
            name: "document_counters",
            schema: "sales",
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
            name: "sales_orders",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                order_date = table.Column<DateOnly>(type: "date", nullable: false),
                expected_date = table.Column<DateOnly>(type: "date", nullable: true),
                warehouse_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                net_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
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
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sales_orders", x => x.id);
                table.CheckConstraint("ck_sales_orders_dates", "expected_date IS NULL OR expected_date >= order_date");
            });

        migrationBuilder.CreateTable(
            name: "deliveries",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                warehouse_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_deliveries", x => x.id);
                table.ForeignKey(
                    name: "fk_deliveries_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "sales",
                    principalTable: "sales_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sales_invoices",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                invoice_date = table.Column<DateOnly>(type: "date", nullable: false),
                ar_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                ar_invoice_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                gross_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sales_invoices", x => x.id);
                table.ForeignKey(
                    name: "fk_sales_invoices_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "sales",
                    principalTable: "sales_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sales_order_lines",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                income_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                delivered = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                invoiced = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sales_order_lines", x => x.id);
                table.CheckConstraint("ck_sales_order_lines_quantities", "quantity > 0 AND unit_price >= 0 AND delivered >= 0 AND delivered <= quantity AND invoiced >= 0 AND invoiced <= delivered");
                table.ForeignKey(
                    name: "fk_sales_order_lines_sales_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "sales",
                    principalTable: "sales_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "delivery_lines",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                delivery_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_delivery_lines", x => x.id);
                table.CheckConstraint("ck_delivery_lines_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "fk_delivery_lines_deliveries_delivery_id",
                    column: x => x.delivery_id,
                    principalSchema: "sales",
                    principalTable: "deliveries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "sales_invoice_lines",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_no = table.Column<int>(type: "integer", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sales_invoice_lines", x => x.id);
                table.CheckConstraint("ck_sales_invoice_lines_amounts", "quantity > 0 AND unit_price >= 0");
                table.ForeignKey(
                    name: "fk_sales_invoice_lines_sales_invoices_invoice_id",
                    column: x => x.invoice_id,
                    principalSchema: "sales",
                    principalTable: "sales_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "sales",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "sales",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_deliveries_number",
            schema: "sales",
            table: "deliveries",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_deliveries_order_id",
            schema: "sales",
            table: "deliveries",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_delivery_lines_delivery_id_order_line_no",
            schema: "sales",
            table: "delivery_lines",
            columns: new[] { "delivery_id", "order_line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_invoice_lines_invoice_id_order_line_no",
            schema: "sales",
            table: "sales_invoice_lines",
            columns: new[] { "invoice_id", "order_line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_invoices_ar_invoice_id",
            schema: "sales",
            table: "sales_invoices",
            column: "ar_invoice_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_invoices_customer_code_invoice_date",
            schema: "sales",
            table: "sales_invoices",
            columns: new[] { "customer_code", "invoice_date" });

        migrationBuilder.CreateIndex(
            name: "ix_sales_invoices_number",
            schema: "sales",
            table: "sales_invoices",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_invoices_order_id",
            schema: "sales",
            table: "sales_invoices",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_sales_order_lines_order_id_line_no",
            schema: "sales",
            table: "sales_order_lines",
            columns: new[] { "order_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_orders_customer_code_order_date",
            schema: "sales",
            table: "sales_orders",
            columns: new[] { "customer_code", "order_date" });

        migrationBuilder.CreateIndex(
            name: "ix_sales_orders_number",
            schema: "sales",
            table: "sales_orders",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "delivery_lines",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "sales_invoice_lines",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "sales_order_lines",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "deliveries",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "sales_invoices",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "sales_orders",
            schema: "sales");
    }
}
