using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261223182318_AddMaker : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "tax_codes",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "posting_rules",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "exchange_rates",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "budgets",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "bank_entries",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "ar_receipts",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "ar_invoices",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "ap_payments",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "ledger",
            table: "ap_bills",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "tax_codes");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "posting_rules");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "exchange_rates");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "budgets");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "bank_entries");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "ar_receipts");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "ar_invoices");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "ap_payments");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "ledger",
            table: "ap_bills");
    }
}
