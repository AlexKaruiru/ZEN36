using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228183037_AddTradeCredits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "credit_used",
            schema: "ledger",
            table: "ar_receipts",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "amount_credited",
            schema: "ledger",
            table: "ar_invoices",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "credit_used",
            schema: "ledger",
            table: "ap_payments",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "amount_credited",
            schema: "ledger",
            table: "ap_bills",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateTable(
            name: "trade_notes",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                supplier_id = table.Column<Guid>(type: "uuid", nullable: true),
                party_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                ar_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                ap_bill_id = table.Column<Guid>(type: "uuid", nullable: true),
                document_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                party_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                net_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                gross_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                credit_used = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                exchange_rate = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: true),
                rate_date = table.Column<DateOnly>(type: "date", nullable: true),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                side = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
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
                table.PrimaryKey("pk_trade_notes", x => x.id);
                table.CheckConstraint("ck_trade_notes_side", "(side = 'Receivable' AND customer_id IS NOT NULL AND supplier_id IS NULL AND ap_bill_id IS NULL) OR (side = 'Payable' AND supplier_id IS NOT NULL AND customer_id IS NULL AND ar_invoice_id IS NULL)");
                table.CheckConstraint("ck_trade_notes_totals", "gross_total = net_total + tax_total AND gross_total > 0");
                table.CheckConstraint("ck_trade_notes_used", "credit_used >= 0 AND credit_used <= gross_total");
                table.ForeignKey(
                    name: "fk_trade_notes_ap_bills_ap_bill_id",
                    column: x => x.ap_bill_id,
                    principalSchema: "ledger",
                    principalTable: "ap_bills",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_trade_notes_ar_invoices_ar_invoice_id",
                    column: x => x.ar_invoice_id,
                    principalSchema: "ledger",
                    principalTable: "ar_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_trade_notes_customers_customer_id",
                    column: x => x.customer_id,
                    principalSchema: "ledger",
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_trade_notes_suppliers_supplier_id",
                    column: x => x.supplier_id,
                    principalSchema: "ledger",
                    principalTable: "suppliers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "trade_note_lines",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                trade_note_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_trade_note_lines", x => x.id);
                table.CheckConstraint("ck_trade_note_lines_amounts", "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0");
                table.ForeignKey(
                    name: "fk_trade_note_lines_trade_notes_trade_note_id",
                    column: x => x.trade_note_id,
                    principalSchema: "ledger",
                    principalTable: "trade_notes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "trade_refunds",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                party_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                bank_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ar_receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                ap_payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                trade_note_id = table.Column<Guid>(type: "uuid", nullable: true),
                source_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                exchange_rate = table.Column<decimal>(type: "numeric(18,8)", precision: 18, scale: 8, nullable: true),
                rate_date = table.Column<DateOnly>(type: "date", nullable: true),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                side = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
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
                table.PrimaryKey("pk_trade_refunds", x => x.id);
                table.CheckConstraint("ck_trade_refunds_amount", "amount > 0");
                table.CheckConstraint("ck_trade_refunds_source", "num_nonnulls(ar_receipt_id, ap_payment_id, trade_note_id) = 1");
                table.ForeignKey(
                    name: "fk_trade_refunds_ap_payments_ap_payment_id",
                    column: x => x.ap_payment_id,
                    principalSchema: "ledger",
                    principalTable: "ap_payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_trade_refunds_ar_receipts_ar_receipt_id",
                    column: x => x.ar_receipt_id,
                    principalSchema: "ledger",
                    principalTable: "ar_receipts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_trade_refunds_trade_notes_trade_note_id",
                    column: x => x.trade_note_id,
                    principalSchema: "ledger",
                    principalTable: "trade_notes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "credit_uses",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                side = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                party_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                ar_receipt_id = table.Column<Guid>(type: "uuid", nullable: true),
                ap_payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                trade_note_id = table.Column<Guid>(type: "uuid", nullable: true),
                source_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ar_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                ap_bill_id = table.Column<Guid>(type: "uuid", nullable: true),
                trade_refund_id = table.Column<Guid>(type: "uuid", nullable: true),
                target_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_credit_uses", x => x.id);
                table.CheckConstraint("ck_credit_uses_amount", "amount > 0");
                table.CheckConstraint("ck_credit_uses_source", "num_nonnulls(ar_receipt_id, ap_payment_id, trade_note_id) = 1");
                table.CheckConstraint("ck_credit_uses_target", "num_nonnulls(ar_invoice_id, ap_bill_id, trade_refund_id) = 1");
                table.ForeignKey(
                    name: "fk_credit_uses_ap_bills_ap_bill_id",
                    column: x => x.ap_bill_id,
                    principalSchema: "ledger",
                    principalTable: "ap_bills",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_credit_uses_ap_payments_ap_payment_id",
                    column: x => x.ap_payment_id,
                    principalSchema: "ledger",
                    principalTable: "ap_payments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_credit_uses_ar_invoices_ar_invoice_id",
                    column: x => x.ar_invoice_id,
                    principalSchema: "ledger",
                    principalTable: "ar_invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_credit_uses_ar_receipts_ar_receipt_id",
                    column: x => x.ar_receipt_id,
                    principalSchema: "ledger",
                    principalTable: "ar_receipts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_credit_uses_trade_notes_trade_note_id",
                    column: x => x.trade_note_id,
                    principalSchema: "ledger",
                    principalTable: "trade_notes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_credit_uses_trade_refunds_trade_refund_id",
                    column: x => x.trade_refund_id,
                    principalSchema: "ledger",
                    principalTable: "trade_refunds",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_ar_invoices_credited",
            schema: "ledger",
            table: "ar_invoices",
            sql: "amount_credited >= 0 AND amount_credited <= gross_total");

        migrationBuilder.AddCheckConstraint(
            name: "ck_ap_bills_credited",
            schema: "ledger",
            table: "ap_bills",
            sql: "amount_credited >= 0 AND amount_credited <= gross_total");

        migrationBuilder.CreateIndex(
            name: "ix_credit_uses_ap_bill_id",
            schema: "ledger",
            table: "credit_uses",
            column: "ap_bill_id");

        migrationBuilder.CreateIndex(
            name: "ix_credit_uses_ap_payment_id",
            schema: "ledger",
            table: "credit_uses",
            column: "ap_payment_id");

        migrationBuilder.CreateIndex(
            name: "ix_credit_uses_ar_invoice_id",
            schema: "ledger",
            table: "credit_uses",
            column: "ar_invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_credit_uses_ar_receipt_id",
            schema: "ledger",
            table: "credit_uses",
            column: "ar_receipt_id");

        migrationBuilder.CreateIndex(
            name: "ix_credit_uses_party_code",
            schema: "ledger",
            table: "credit_uses",
            column: "party_code");

        migrationBuilder.CreateIndex(
            name: "ix_credit_uses_trade_note_id",
            schema: "ledger",
            table: "credit_uses",
            column: "trade_note_id");

        migrationBuilder.CreateIndex(
            name: "ix_credit_uses_trade_refund_id",
            schema: "ledger",
            table: "credit_uses",
            column: "trade_refund_id");

        migrationBuilder.CreateIndex(
            name: "ix_trade_note_lines_trade_note_id_line_no",
            schema: "ledger",
            table: "trade_note_lines",
            columns: new[] { "trade_note_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_trade_notes_ap_bill_id",
            schema: "ledger",
            table: "trade_notes",
            column: "ap_bill_id");

        migrationBuilder.CreateIndex(
            name: "ix_trade_notes_ar_invoice_id",
            schema: "ledger",
            table: "trade_notes",
            column: "ar_invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_trade_notes_customer_id",
            schema: "ledger",
            table: "trade_notes",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_trade_notes_number",
            schema: "ledger",
            table: "trade_notes",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_trade_notes_party_code",
            schema: "ledger",
            table: "trade_notes",
            column: "party_code");

        migrationBuilder.CreateIndex(
            name: "ix_trade_notes_supplier_id",
            schema: "ledger",
            table: "trade_notes",
            column: "supplier_id");

        migrationBuilder.CreateIndex(
            name: "ix_trade_refunds_ap_payment_id",
            schema: "ledger",
            table: "trade_refunds",
            column: "ap_payment_id");

        migrationBuilder.CreateIndex(
            name: "ix_trade_refunds_ar_receipt_id",
            schema: "ledger",
            table: "trade_refunds",
            column: "ar_receipt_id");

        migrationBuilder.CreateIndex(
            name: "ix_trade_refunds_number",
            schema: "ledger",
            table: "trade_refunds",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_trade_refunds_party_code",
            schema: "ledger",
            table: "trade_refunds",
            column: "party_code");

        migrationBuilder.CreateIndex(
            name: "ix_trade_refunds_trade_note_id",
            schema: "ledger",
            table: "trade_refunds",
            column: "trade_note_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "credit_uses",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "trade_note_lines",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "trade_refunds",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "trade_notes",
            schema: "ledger");

        migrationBuilder.DropCheckConstraint(
            name: "ck_ar_invoices_credited",
            schema: "ledger",
            table: "ar_invoices");

        migrationBuilder.DropCheckConstraint(
            name: "ck_ap_bills_credited",
            schema: "ledger",
            table: "ap_bills");

        migrationBuilder.DropColumn(
            name: "credit_used",
            schema: "ledger",
            table: "ar_receipts");

        migrationBuilder.DropColumn(
            name: "amount_credited",
            schema: "ledger",
            table: "ar_invoices");

        migrationBuilder.DropColumn(
            name: "credit_used",
            schema: "ledger",
            table: "ap_payments");

        migrationBuilder.DropColumn(
            name: "amount_credited",
            schema: "ledger",
            table: "ap_bills");
    }
}
