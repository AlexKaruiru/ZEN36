using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.FixedAssets.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261223182310_AddMaker : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "fa",
            table: "disposals",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "fa",
            table: "depreciation_runs",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "fa",
            table: "assets",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "maker",
            schema: "fa",
            table: "adjustments",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "maker",
            schema: "fa",
            table: "disposals");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "fa",
            table: "depreciation_runs");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "fa",
            table: "assets");

        migrationBuilder.DropColumn(
            name: "maker",
            schema: "fa",
            table: "adjustments");
    }
}
