using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221112913_AddPasswordNeverExpires : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "password_never_expires",
            schema: "iam",
            table: "user_credentials",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "password_never_expires",
            schema: "iam",
            table: "user_credentials");
    }
}
