using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Banking.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261224191813_AddJournalId : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "journal_id",
            schema: "bnk",
            table: "gl_batches",
            type: "uuid",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "journal_id",
            schema: "bnk",
            table: "gl_batches");
    }
}
