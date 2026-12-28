using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228052826_AddSourceModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "source_module",
            schema: "ledger",
            table: "ar_invoices",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "source_module",
            schema: "ledger",
            table: "ap_bills",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "source_module",
            schema: "ledger",
            table: "ar_invoices");

        migrationBuilder.DropColumn(
            name: "source_module",
            schema: "ledger",
            table: "ap_bills");
    }
}
