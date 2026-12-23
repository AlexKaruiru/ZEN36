using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Procurement.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261223182318_AddMaker : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "proc",
            table: "purchase_orders",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "proc",
            table: "goods_receipts",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "maker",
            schema: "proc",
            table: "purchase_orders");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "proc",
            table: "goods_receipts");
    }
}
