using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Procurement.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230124621_AddForeignStockOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines");

        migrationBuilder.AddColumn<decimal>(
            name: "unbilled_value",
            schema: "proc",
            table: "purchase_order_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "exchange_rate",
            schema: "proc",
            table: "goods_receipts",
            type: "numeric(18,8)",
            precision: 18,
            scale: 8,
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "rate_date",
            schema: "proc",
            table: "goods_receipts",
            type: "date",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= received AND unbilled_value >= 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines");

        migrationBuilder.DropColumn(
            name: "unbilled_value",
            schema: "proc",
            table: "purchase_order_lines");

        migrationBuilder.DropColumn(
            name: "exchange_rate",
            schema: "proc",
            table: "goods_receipts");

        migrationBuilder.DropColumn(
            name: "rate_date",
            schema: "proc",
            table: "goods_receipts");

        migrationBuilder.AddCheckConstraint(
            name: "ck_purchase_order_lines_quantities",
            schema: "proc",
            table: "purchase_order_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= received");
    }
}
