using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Pos.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231044744_AddOffersOnSales : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.AddColumn<decimal>(
            name: "discount",
            schema: "pos",
            table: "sale_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<string>(
            name: "offer_code",
            schema: "pos",
            table: "sale_lines",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "offer_name",
            schema: "pos",
            table: "sale_lines",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines",
            sql: "quantity > 0 AND pack_size > 0 AND unit_price >= 0 AND net + tax = gross AND gross >= 0 AND discount >= 0 AND (discount = 0) = (offer_code IS NULL)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.DropColumn(
            name: "discount",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.DropColumn(
            name: "offer_code",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.DropColumn(
            name: "offer_name",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.AddCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines",
            sql: "quantity > 0 AND pack_size > 0 AND unit_price >= 0 AND net + tax = gross");
    }
}
