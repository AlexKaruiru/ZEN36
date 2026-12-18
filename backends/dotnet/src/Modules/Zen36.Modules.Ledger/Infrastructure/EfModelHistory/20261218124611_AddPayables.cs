using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261218124611_AddPayables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "suppliers",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                payable_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                payment_terms_days = table.Column<int>(type: "integer", nullable: false),
                tax_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_suppliers", x => x.id);
                table.CheckConstraint("ck_suppliers_terms", "payment_terms_days BETWEEN 0 AND 365");
                table.ForeignKey(
                    name: "fk_suppliers_currencies_currency_code",
                    column: x => x.currency_code,
                    principalSchema: "ledger",
                    principalTable: "currencies",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ap_bills",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                supplier_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                bill_date = table.Column<DateOnly>(type: "date", nullable: false),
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
                table.PrimaryKey("pk_ap_bills", x => x.id);
                table.CheckConstraint("ck_ap_bills_due", "due_date >= bill_date");
                table.CheckConstraint("ck_ap_bills_paid", "amount_paid >= 0 AND amount_paid <= gross_total");
                table.CheckConstraint("ck_ap_bills_totals", "gross_total = net_total + tax_total AND gross_total > 0");
                table.ForeignKey(
                    name: "fk_ap_bills_suppliers_supplier_id",
                    column: x => x.supplier_id,
                    principalSchema: "ledger",
                    principalTable: "suppliers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ap_payments",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                supplier_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                payment_date = table.Column<DateOnly>(type: "date", nullable: false),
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
                table.PrimaryKey("pk_ap_payments", x => x.id);
                table.CheckConstraint("ck_ap_payments_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_ap_payments_suppliers_supplier_id",
                    column: x => x.supplier_id,
                    principalSchema: "ledger",
                    principalTable: "suppliers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ap_bill_lines",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ap_bill_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ap_bill_lines", x => x.id);
                table.CheckConstraint("ck_ap_bill_lines_amounts", "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0");
                table.ForeignKey(
                    name: "fk_ap_bill_lines_ap_bills_ap_bill_id",
                    column: x => x.ap_bill_id,
                    principalSchema: "ledger",
                    principalTable: "ap_bills",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ap_payment_allocations",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ap_payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                ap_bill_id = table.Column<Guid>(type: "uuid", nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ap_payment_allocations", x => x.id);
                table.CheckConstraint("ck_ap_payment_allocations_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_ap_payment_allocations_ap_bills_ap_bill_id",
                    column: x => x.ap_bill_id,
                    principalSchema: "ledger",
                    principalTable: "ap_bills",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_ap_payment_allocations_ap_payments_ap_payment_id",
                    column: x => x.ap_payment_id,
                    principalSchema: "ledger",
                    principalTable: "ap_payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_ap_bill_lines_ap_bill_id_line_no",
            schema: "ledger",
            table: "ap_bill_lines",
            columns: new[] { "ap_bill_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ap_bills_number",
            schema: "ledger",
            table: "ap_bills",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ap_bills_supplier_id_bill_date",
            schema: "ledger",
            table: "ap_bills",
            columns: new[] { "supplier_id", "bill_date" });

        migrationBuilder.CreateIndex(
            name: "ix_ap_bills_supplier_id_supplier_invoice_number",
            schema: "ledger",
            table: "ap_bills",
            columns: new[] { "supplier_id", "supplier_invoice_number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ap_payment_allocations_ap_bill_id",
            schema: "ledger",
            table: "ap_payment_allocations",
            column: "ap_bill_id");

        migrationBuilder.CreateIndex(
            name: "ix_ap_payment_allocations_ap_payment_id_ap_bill_id",
            schema: "ledger",
            table: "ap_payment_allocations",
            columns: new[] { "ap_payment_id", "ap_bill_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ap_payments_number",
            schema: "ledger",
            table: "ap_payments",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ap_payments_supplier_id_payment_date",
            schema: "ledger",
            table: "ap_payments",
            columns: new[] { "supplier_id", "payment_date" });

        migrationBuilder.CreateIndex(
            name: "ix_suppliers_code",
            schema: "ledger",
            table: "suppliers",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_suppliers_currency_code",
            schema: "ledger",
            table: "suppliers",
            column: "currency_code");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ap_bill_lines",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "ap_payment_allocations",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "ap_bills",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "ap_payments",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "suppliers",
            schema: "ledger");
    }
}
