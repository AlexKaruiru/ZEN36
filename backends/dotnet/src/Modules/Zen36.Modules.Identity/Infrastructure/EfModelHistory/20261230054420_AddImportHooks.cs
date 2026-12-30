using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230054420_AddImportHooks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "import_hooks",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                app_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                target = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                rows_at = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                fields = table.Column<string>(type: "jsonb", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_import_hooks", x => x.id);
                table.ForeignKey(
                    name: "fk_import_hooks_connected_apps_app_id",
                    column: x => x.app_id,
                    principalSchema: "iam",
                    principalTable: "connected_apps",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "import_deliveries",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                hook_id = table.Column<Guid>(type: "uuid", nullable: false),
                delivery_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                rows = table.Column<int>(type: "integer", nullable: false),
                body = table.Column<string>(type: "text", nullable: true),
                problems = table.Column<string>(type: "jsonb", nullable: false),
                tries = table.Column<int>(type: "integer", nullable: false),
                tried_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                handled_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                handled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_import_deliveries", x => x.id);
                table.ForeignKey(
                    name: "fk_import_deliveries_import_hooks_hook_id",
                    column: x => x.hook_id,
                    principalSchema: "iam",
                    principalTable: "import_hooks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_import_deliveries_hook_id_delivery_key",
            schema: "iam",
            table: "import_deliveries",
            columns: new[] { "hook_id", "delivery_key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_import_deliveries_hook_id_received_at",
            schema: "iam",
            table: "import_deliveries",
            columns: new[] { "hook_id", "received_at" });

        migrationBuilder.CreateIndex(
            name: "ix_import_hooks_app_id",
            schema: "iam",
            table: "import_hooks",
            column: "app_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "import_deliveries",
            schema: "iam");

        migrationBuilder.DropTable(
            name: "import_hooks",
            schema: "iam");
    }
}
