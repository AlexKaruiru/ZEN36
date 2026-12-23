using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Sales.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261223182320_AddMaker : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "sales",
            table: "sales_orders",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "sales",
            table: "deliveries",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "maker",
            schema: "sales",
            table: "sales_orders");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "sales",
            table: "deliveries");
    }
}
