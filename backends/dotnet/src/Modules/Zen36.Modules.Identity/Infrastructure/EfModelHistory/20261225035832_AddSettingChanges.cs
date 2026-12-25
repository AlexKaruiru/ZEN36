using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261225035832_AddSettingChanges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "setting_changes",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                old_value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                new_value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                maker = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_setting_changes", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_setting_changes_key_verified_at",
            schema: "iam",
            table: "setting_changes",
            columns: new[] { "key", "verified_at" });

        migrationBuilder.CreateIndex(
            name: "ux_setting_changes_waiting",
            schema: "iam",
            table: "setting_changes",
            column: "key",
            unique: true,
            filter: "status = 'Pending' AND NOT is_deleted");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "setting_changes",
            schema: "iam");
    }
}
