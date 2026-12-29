using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Sales.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261229082508_AddQuotesAndPrices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "quote_id",
            schema: "sales",
            table: "sales_orders",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "quote_number",
            schema: "sales",
            table: "sales_orders",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "agreed_price",
            schema: "sales",
            table: "sales_order_lines",
            type: "numeric(19,6)",
            precision: 19,
            scale: 6,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "base_price",
            schema: "sales",
            table: "sales_order_lines",
            type: "numeric(19,6)",
            precision: 19,
            scale: 6,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "discount_percent",
            schema: "sales",
            table: "sales_order_lines",
            type: "numeric(5,2)",
            precision: 5,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateTable(
            name: "price_lists",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                is_default = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_price_lists", x => x.id);
                table.CheckConstraint("ck_price_lists_default", "is_active OR NOT is_default");
            });

        migrationBuilder.CreateTable(
            name: "sales_quotes",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                customer_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                quote_date = table.Column<DateOnly>(type: "date", nullable: false),
                valid_until = table.Column<DateOnly>(type: "date", nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                decline_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                order_id = table.Column<Guid>(type: "uuid", nullable: true),
                order_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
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
                table.PrimaryKey("pk_sales_quotes", x => x.id);
                table.CheckConstraint("ck_sales_quotes_dates", "valid_until >= quote_date");
                table.CheckConstraint("ck_sales_quotes_outcome", "(outcome = 'Ordered') = (order_id IS NOT NULL) AND (outcome = 'Declined') = (decline_reason IS NOT NULL)");
            });

        migrationBuilder.CreateTable(
            name: "customer_terms",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                price_list_id = table.Column<Guid>(type: "uuid", nullable: true),
                discount_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_customer_terms", x => x.id);
                table.CheckConstraint("ck_customer_terms_discount", "discount_percent BETWEEN 0 AND 100");
                table.ForeignKey(
                    name: "fk_customer_terms_price_lists_price_list_id",
                    column: x => x.price_list_id,
                    principalSchema: "sales",
                    principalTable: "price_lists",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "list_prices",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                price_list_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                min_quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_list_prices", x => x.id);
                table.CheckConstraint("ck_list_prices_values", "min_quantity >= 0 AND unit_price >= 0");
                table.ForeignKey(
                    name: "fk_list_prices_price_lists_price_list_id",
                    column: x => x.price_list_id,
                    principalSchema: "sales",
                    principalTable: "price_lists",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "sales_quote_lines",
            schema: "sales",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                income_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                base_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                discount_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                agreed_price = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: true),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sales_quote_lines", x => x.id);
                table.CheckConstraint("ck_sales_quote_lines_amounts", "quantity > 0 AND base_price >= 0 AND discount_percent BETWEEN 0 AND 100 AND unit_price >= 0");
                table.ForeignKey(
                    name: "fk_sales_quote_lines_sales_quotes_quote_id",
                    column: x => x.quote_id,
                    principalSchema: "sales",
                    principalTable: "sales_quotes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_customer_terms_customer_code",
            schema: "sales",
            table: "customer_terms",
            column: "customer_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_customer_terms_price_list_id",
            schema: "sales",
            table: "customer_terms",
            column: "price_list_id");

        migrationBuilder.CreateIndex(
            name: "ix_list_prices_price_list_id_item_code_min_quantity_effective_",
            schema: "sales",
            table: "list_prices",
            columns: new[] { "price_list_id", "item_code", "min_quantity", "effective_from" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_price_lists_code",
            schema: "sales",
            table: "price_lists",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_price_lists_default",
            schema: "sales",
            table: "price_lists",
            column: "currency_code",
            unique: true,
            filter: "is_default");

        migrationBuilder.CreateIndex(
            name: "ix_sales_quote_lines_quote_id_line_no",
            schema: "sales",
            table: "sales_quote_lines",
            columns: new[] { "quote_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_quotes_number",
            schema: "sales",
            table: "sales_quotes",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_quotes_order_id",
            schema: "sales",
            table: "sales_quotes",
            column: "order_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sales_quotes_outcome_valid_until",
            schema: "sales",
            table: "sales_quotes",
            columns: new[] { "outcome", "valid_until" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "customer_terms",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "list_prices",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "sales_quote_lines",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "price_lists",
            schema: "sales");

        migrationBuilder.DropTable(
            name: "sales_quotes",
            schema: "sales");

        migrationBuilder.DropColumn(
            name: "quote_id",
            schema: "sales",
            table: "sales_orders");

        migrationBuilder.DropColumn(
            name: "quote_number",
            schema: "sales",
            table: "sales_orders");

        migrationBuilder.DropColumn(
            name: "agreed_price",
            schema: "sales",
            table: "sales_order_lines");

        migrationBuilder.DropColumn(
            name: "base_price",
            schema: "sales",
            table: "sales_order_lines");

        migrationBuilder.DropColumn(
            name: "discount_percent",
            schema: "sales",
            table: "sales_order_lines");
    }
}
