using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261218123613_AddReceivables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "customers",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                receivable_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                payment_terms_days = table.Column<int>(type: "integer", nullable: false),
                credit_limit = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                tax_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_customers", x => x.id);
                table.CheckConstraint("ck_customers_terms", "payment_terms_days BETWEEN 0 AND 365 AND (credit_limit IS NULL OR credit_limit >= 0)");
                table.ForeignKey(
                    name: "fk_customers_currencies_currency_code",
                    column: x => x.currency_code,
                    principalSchema: "ledger",
                    principalTable: "currencies",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "document_counters",
            schema: "ledger",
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
            name: "ar_invoices",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                invoice_date = table.Column<DateOnly>(type: "date", nullable: false),
                due_date = table.Column<DateOnly>(type: "date", nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                net_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                gross_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                amount_paid = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                exchange_rate = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: true),
                rate_date = table.Column<DateOnly>(type: "date", nullable: true),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                table.PrimaryKey("pk_ar_invoices", x => x.id);
                table.CheckConstraint("ck_ar_invoices_due", "due_date >= invoice_date");
                table.CheckConstraint("ck_ar_invoices_paid", "amount_paid >= 0 AND amount_paid <= gross_total");
                table.CheckConstraint("ck_ar_invoices_totals", "gross_total = net_total + tax_total AND gross_total > 0");
                table.ForeignKey(
                    name: "fk_ar_invoices_customers_customer_id",
                    column: x => x.customer_id,
                    principalSchema: "ledger",
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ar_receipts",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                receipt_date = table.Column<DateOnly>(type: "date", nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                bank_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                exchange_rate = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: true),
                rate_date = table.Column<DateOnly>(type: "date", nullable: true),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                table.PrimaryKey("pk_ar_receipts", x => x.id);
                table.CheckConstraint("ck_ar_receipts_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_ar_receipts_customers_customer_id",
                    column: x => x.customer_id,
                    principalSchema: "ledger",
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ar_invoice_lines",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ar_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                income_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ar_invoice_lines", x => x.id);
                table.CheckConstraint("ck_ar_invoice_lines_amounts", "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0");
                table.ForeignKey(
                    name: "fk_ar_invoice_lines_ar_invoices_ar_invoice_id",
                    column: x => x.ar_invoice_id,
                    principalSchema: "ledger",
                    principalTable: "ar_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ar_receipt_allocations",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ar_receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                ar_invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ar_receipt_allocations", x => x.id);
                table.CheckConstraint("ck_ar_receipt_allocations_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_ar_receipt_allocations_ar_invoices_ar_invoice_id",
                    column: x => x.ar_invoice_id,
                    principalSchema: "ledger",
                    principalTable: "ar_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_ar_receipt_allocations_ar_receipts_ar_receipt_id",
                    column: x => x.ar_receipt_id,
                    principalSchema: "ledger",
                    principalTable: "ar_receipts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_ar_invoice_lines_ar_invoice_id_line_no",
            schema: "ledger",
            table: "ar_invoice_lines",
            columns: new[] { "ar_invoice_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ar_invoices_customer_id_invoice_date",
            schema: "ledger",
            table: "ar_invoices",
            columns: new[] { "customer_id", "invoice_date" });

        migrationBuilder.CreateIndex(
            name: "ix_ar_invoices_number",
            schema: "ledger",
            table: "ar_invoices",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ar_receipt_allocations_ar_invoice_id",
            schema: "ledger",
            table: "ar_receipt_allocations",
            column: "ar_invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_ar_receipt_allocations_ar_receipt_id_ar_invoice_id",
            schema: "ledger",
            table: "ar_receipt_allocations",
            columns: new[] { "ar_receipt_id", "ar_invoice_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ar_receipts_customer_id_receipt_date",
            schema: "ledger",
            table: "ar_receipts",
            columns: new[] { "customer_id", "receipt_date" });

        migrationBuilder.CreateIndex(
            name: "ix_ar_receipts_number",
            schema: "ledger",
            table: "ar_receipts",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_customers_code",
            schema: "ledger",
            table: "customers",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_customers_currency_code",
            schema: "ledger",
            table: "customers",
            column: "currency_code");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ar_invoice_lines",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "ar_receipt_allocations",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "ar_invoices",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "ar_receipts",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "customers",
            schema: "ledger");
    }
}
