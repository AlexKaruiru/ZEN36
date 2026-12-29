using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261229165157_AddConnectedApps : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "connected_apps",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                contact = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                role_id = table.Column<Guid>(type: "uuid", nullable: false),
                requests_per_minute = table.Column<int>(type: "integer", nullable: false),
                allowed_addresses = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                is_disabled = table.Column<bool>(type: "boolean", nullable: false),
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
                table.PrimaryKey("pk_connected_apps", x => x.id);
                table.ForeignKey(
                    name: "fk_connected_apps_roles_role_id",
                    column: x => x.role_id,
                    principalSchema: "iam",
                    principalTable: "roles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "app_keys",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                app_id = table.Column<Guid>(type: "uuid", nullable: false),
                prefix = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_app_keys", x => x.id);
                table.ForeignKey(
                    name: "fk_app_keys_connected_apps_app_id",
                    column: x => x.app_id,
                    principalSchema: "iam",
                    principalTable: "connected_apps",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_app_keys_app_id",
            schema: "iam",
            table: "app_keys",
            column: "app_id");

        migrationBuilder.CreateIndex(
            name: "ix_app_keys_prefix",
            schema: "iam",
            table: "app_keys",
            column: "prefix",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_connected_apps_code",
            schema: "iam",
            table: "connected_apps",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_connected_apps_role_id",
            schema: "iam",
            table: "connected_apps",
            column: "role_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "app_keys",
            schema: "iam");

        migrationBuilder.DropTable(
            name: "connected_apps",
            schema: "iam");
    }
}
