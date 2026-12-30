using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230065333_AddCompanyColour : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "colour",
            schema: "iam",
            table: "company_details",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "colour",
            schema: "iam",
            table: "company_details");
    }
}
