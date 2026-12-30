using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230124513_AddForeignStockOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_trade_note_lines_amounts",
            schema: "ledger",
            table: "trade_note_lines");

        migrationBuilder.DropCheckConstraint(
            name: "ck_ap_bill_lines_amounts",
            schema: "ledger",
            table: "ap_bill_lines");

        migrationBuilder.AddColumn<decimal>(
            name: "base_net",
            schema: "ledger",
            table: "trade_note_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "base_net",
            schema: "ledger",
            table: "ap_bill_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_trade_note_lines_amounts",
            schema: "ledger",
            table: "trade_note_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0 AND base_net >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "ck_ap_bill_lines_amounts",
            schema: "ledger",
            table: "ap_bill_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0 AND base_net >= 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_trade_note_lines_amounts",
            schema: "ledger",
            table: "trade_note_lines");

        migrationBuilder.DropCheckConstraint(
            name: "ck_ap_bill_lines_amounts",
            schema: "ledger",
            table: "ap_bill_lines");

        migrationBuilder.DropColumn(
            name: "base_net",
            schema: "ledger",
            table: "trade_note_lines");

        migrationBuilder.DropColumn(
            name: "base_net",
            schema: "ledger",
            table: "ap_bill_lines");

        migrationBuilder.AddCheckConstraint(
            name: "ck_trade_note_lines_amounts",
            schema: "ledger",
            table: "trade_note_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "ck_ap_bill_lines_amounts",
            schema: "ledger",
            table: "ap_bill_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0");
    }
}
