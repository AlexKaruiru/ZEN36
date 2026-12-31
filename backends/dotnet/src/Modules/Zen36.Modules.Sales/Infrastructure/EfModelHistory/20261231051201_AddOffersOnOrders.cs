using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Sales.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231051201_AddOffersOnOrders : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "offer_code",
            schema: "sales",
            table: "sales_quote_lines",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "offer_name",
            schema: "sales",
            table: "sales_quote_lines",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "offer_code",
            schema: "sales",
            table: "sales_order_lines",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "offer_name",
            schema: "sales",
            table: "sales_order_lines",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "offer_code",
            schema: "sales",
            table: "sales_quote_lines");

        migrationBuilder.DropColumn(
            name: "offer_name",
            schema: "sales",
            table: "sales_quote_lines");

        migrationBuilder.DropColumn(
            name: "offer_code",
            schema: "sales",
            table: "sales_order_lines");

        migrationBuilder.DropColumn(
            name: "offer_name",
            schema: "sales",
            table: "sales_order_lines");
    }
}
