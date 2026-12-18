using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261218132721_AddJournalIdempotencyKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "idempotency_key",
            schema: "ledger",
            table: "journal_entries",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_journal_entries_idempotency_key",
            schema: "ledger",
            table: "journal_entries",
            column: "idempotency_key",
            unique: true,
            filter: "idempotency_key IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_journal_entries_idempotency_key",
            schema: "ledger",
            table: "journal_entries");

        migrationBuilder.DropColumn(
            name: "idempotency_key",
            schema: "ledger",
            table: "journal_entries");
    }
}
