using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Pos.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221073148_InitialPos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "pos");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "pos",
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
            schema: "pos",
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
            name: "payment_methods",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payment_methods", x => x.id);
                table.CheckConstraint("ck_payment_methods_account", "(kind = 'Cash') = (account_code IS NULL)");
            });

        migrationBuilder.CreateTable(
            name: "tills",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                warehouse_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                cash_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tills", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "shifts",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                till_id = table.Column<Guid>(type: "uuid", nullable: false),
                till_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                cashier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                opening_float = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                expected_cash = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                counted_cash = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                variance = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                close_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                journal_number = table.Column<long>(type: "bigint", nullable: true),
                stock_issue_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                posted = table.Column<bool>(type: "boolean", nullable: false),
                posting_error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shifts", x => x.id);
                table.CheckConstraint("ck_shifts_closed", "(status = 'Closed') = (closed_at IS NOT NULL AND counted_cash IS NOT NULL AND expected_cash IS NOT NULL AND variance IS NOT NULL)");
                table.CheckConstraint("ck_shifts_float", "opening_float >= 0");
                table.ForeignKey(
                    name: "fk_shifts_tills_till_id",
                    column: x => x.till_id,
                    principalSchema: "pos",
                    principalTable: "tills",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sales",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                client_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                sold_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                customer_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                change = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                void_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sales", x => x.id);
                table.CheckConstraint("ck_sales_amounts", "total >= 0 AND change >= 0");
                table.ForeignKey(
                    name: "fk_sales_shifts_shift_id",
                    column: x => x.shift_id,
                    principalSchema: "pos",
                    principalTable: "shifts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sale_lines",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                sale_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                gross = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                output_tax_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sale_lines", x => x.id);
                table.CheckConstraint("ck_sale_lines_amounts", "quantity > 0 AND unit_price >= 0 AND net + tax = gross");
                table.ForeignKey(
                    name: "fk_sale_lines_sales_sale_id",
                    column: x => x.sale_id,
                    principalSchema: "pos",
                    principalTable: "sales",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sale_payments",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                sale_id = table.Column<Guid>(type: "uuid", nullable: false),
                method_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sale_payments", x => x.id);
                table.CheckConstraint("ck_sale_payments_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_sale_payments_sales_sale_id",
                    column: x => x.sale_id,
                    principalSchema: "pos",
                    principalTable: "sales",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "pos",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "pos",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_payment_methods_code",
            schema: "pos",
            table: "payment_methods",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sale_lines_sale_id_line_no",
            schema: "pos",
            table: "sale_lines",
            columns: new[] { "sale_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sale_payments_sale_id",
            schema: "pos",
            table: "sale_payments",
            column: "sale_id");

        migrationBuilder.CreateIndex(
            name: "ix_sales_client_reference",
            schema: "pos",
            table: "sales",
            column: "client_reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_number",
            schema: "pos",
            table: "sales",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_shift_id",
            schema: "pos",
            table: "sales",
            column: "shift_id");

        migrationBuilder.CreateIndex(
            name: "ix_shifts_number",
            schema: "pos",
            table: "shifts",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_shifts_status_posted",
            schema: "pos",
            table: "shifts",
            columns: new[] { "status", "posted" });

        migrationBuilder.CreateIndex(
            name: "ix_shifts_till_id",
            schema: "pos",
            table: "shifts",
            column: "till_id",
            unique: true,
            filter: "status = 'Open'");

        migrationBuilder.CreateIndex(
            name: "ix_tills_code",
            schema: "pos",
            table: "tills",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "payment_methods",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "sale_lines",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "sale_payments",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "sales",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "shifts",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "tills",
            schema: "pos");
    }
}
