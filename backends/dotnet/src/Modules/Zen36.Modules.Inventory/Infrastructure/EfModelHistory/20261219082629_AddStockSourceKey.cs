using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219082629_AddStockSourceKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "source_key",
            schema: "inv",
            table: "stock_documents",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_stock_documents_source_key",
            schema: "inv",
            table: "stock_documents",
            column: "source_key",
            unique: true,
            filter: "source_key IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_stock_documents_source_key",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropColumn(
            name: "source_key",
            schema: "inv",
            table: "stock_documents");
    }
}
