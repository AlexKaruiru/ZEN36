using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261224172501_AddCompanyDetails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "company_details",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                website = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                tax_pin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                logo = table.Column<string>(type: "character varying(200000)", maxLength: 200000, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_company_details", x => x.id);
                table.ForeignKey(
                    name: "fk_company_details_org_units_id",
                    column: x => x.id,
                    principalSchema: "iam",
                    principalTable: "org_units",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "company_details",
            schema: "iam");
    }
}
