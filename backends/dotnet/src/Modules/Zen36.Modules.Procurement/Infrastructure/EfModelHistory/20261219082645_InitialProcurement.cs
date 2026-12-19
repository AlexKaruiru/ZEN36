using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Procurement.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219082645_InitialProcurement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "proc");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "proc",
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
            schema: "proc",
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
            name: "purchase_orders",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                table.PrimaryKey("pk_purchase_orders", x => x.id);
                table.CheckConstraint("ck_purchase_orders_dates", "expected_date IS NULL OR expected_date >= order_date");
            });

        migrationBuilder.CreateTable(
            name: "goods_receipts",
            schema: "proc",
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
                table.PrimaryKey("pk_goods_receipts", x => x.id);
                table.ForeignKey(
                    name: "fk_goods_receipts_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "proc",
                    principalTable: "purchase_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "purchase_order_lines",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                received = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                invoiced = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_purchase_order_lines", x => x.id);
                table.CheckConstraint("ck_purchase_order_lines_kind", "(item_code IS NULL) <> (expense_account_code IS NULL)");
                table.CheckConstraint("ck_purchase_order_lines_quantities", "quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND invoiced <= received");
                table.ForeignKey(
                    name: "fk_purchase_order_lines_purchase_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "proc",
                    principalTable: "purchase_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "supplier_invoices",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                invoice_date = table.Column<DateOnly>(type: "date", nullable: false),
                bill_id = table.Column<Guid>(type: "uuid", nullable: false),
                bill_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                gross_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_supplier_invoices", x => x.id);
                table.ForeignKey(
                    name: "fk_supplier_invoices_purchase_orders_order_id",
                    column: x => x.order_id,
                    principalSchema: "proc",
                    principalTable: "purchase_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "goods_receipt_lines",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_goods_receipt_lines", x => x.id);
                table.CheckConstraint("ck_goods_receipt_lines_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "fk_goods_receipt_lines_goods_receipts_receipt_id",
                    column: x => x.receipt_id,
                    principalSchema: "proc",
                    principalTable: "goods_receipts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "supplier_invoice_lines",
            schema: "proc",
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
                table.PrimaryKey("pk_supplier_invoice_lines", x => x.id);
                table.CheckConstraint("ck_supplier_invoice_lines_amounts", "quantity > 0 AND unit_price >= 0");
                table.ForeignKey(
                    name: "fk_supplier_invoice_lines_supplier_invoices_invoice_id",
                    column: x => x.invoice_id,
                    principalSchema: "proc",
                    principalTable: "supplier_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "proc",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "proc",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_goods_receipt_lines_receipt_id_order_line_no",
            schema: "proc",
            table: "goods_receipt_lines",
            columns: new[] { "receipt_id", "order_line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_goods_receipts_number",
            schema: "proc",
            table: "goods_receipts",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_goods_receipts_order_id",
            schema: "proc",
            table: "goods_receipts",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_purchase_order_lines_order_id_line_no",
            schema: "proc",
            table: "purchase_order_lines",
            columns: new[] { "order_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_purchase_orders_number",
            schema: "proc",
            table: "purchase_orders",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_purchase_orders_supplier_code_order_date",
            schema: "proc",
            table: "purchase_orders",
            columns: new[] { "supplier_code", "order_date" });

        migrationBuilder.CreateIndex(
            name: "ix_supplier_invoice_lines_invoice_id_order_line_no",
            schema: "proc",
            table: "supplier_invoice_lines",
            columns: new[] { "invoice_id", "order_line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_supplier_invoices_bill_id",
            schema: "proc",
            table: "supplier_invoices",
            column: "bill_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_supplier_invoices_number",
            schema: "proc",
            table: "supplier_invoices",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_supplier_invoices_order_id",
            schema: "proc",
            table: "supplier_invoices",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_supplier_invoices_supplier_code_supplier_invoice_number",
            schema: "proc",
            table: "supplier_invoices",
            columns: new[] { "supplier_code", "supplier_invoice_number" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "goods_receipt_lines",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "purchase_order_lines",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "supplier_invoice_lines",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "goods_receipts",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "supplier_invoices",
            schema: "proc");

        migrationBuilder.DropTable(
            name: "purchase_orders",
            schema: "proc");
    }
}
