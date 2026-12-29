using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228194813_AddTradeNoteSource : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "reference",
            schema: "ledger",
            table: "trade_notes",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "source_module",
            schema: "ledger",
            table: "trade_notes",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_trade_notes_source_module_reference",
            schema: "ledger",
            table: "trade_notes",
            columns: new[] { "source_module", "reference" },
            unique: true,
            filter: "source_module IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_trade_notes_source_module_reference",
            schema: "ledger",
            table: "trade_notes");

        migrationBuilder.DropColumn(
            name: "reference",
            schema: "ledger",
            table: "trade_notes");

        migrationBuilder.DropColumn(
            name: "source_module",
            schema: "ledger",
            table: "trade_notes");
    }
}
