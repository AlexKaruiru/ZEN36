using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261223182311_AddMaker : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "inv",
            table: "stock_documents",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "maker",
            schema: "inv",
            table: "stock_documents");
    }
}
