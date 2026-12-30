using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Pos.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230062847_AddPacksAndListPrice : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.AlterColumn<string>(
            name: "item_code",
            schema: "pos",
            table: "sale_lines",
            type: "character varying(30)",
            maxLength: 30,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(20)",
            oldMaxLength: 20);

        migrationBuilder.AddColumn<decimal>(
            name: "list_price",
            schema: "pos",
            table: "sale_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "pack",
            schema: "pos",
            table: "sale_lines",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "pack_size",
            schema: "pos",
            table: "sale_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 1m);

        migrationBuilder.AddCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines",
            sql: "quantity > 0 AND pack_size > 0 AND unit_price >= 0 AND net + tax = gross");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.DropColumn(
            name: "list_price",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.DropColumn(
            name: "pack",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.DropColumn(
            name: "pack_size",
            schema: "pos",
            table: "sale_lines");

        migrationBuilder.AlterColumn<string>(
            name: "item_code",
            schema: "pos",
            table: "sale_lines",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(30)",
            oldMaxLength: 30);

        migrationBuilder.AddCheckConstraint(
            name: "ck_sale_lines_amounts",
            schema: "pos",
            table: "sale_lines",
            sql: "quantity > 0 AND unit_price >= 0 AND net + tax = gross");
    }
}
