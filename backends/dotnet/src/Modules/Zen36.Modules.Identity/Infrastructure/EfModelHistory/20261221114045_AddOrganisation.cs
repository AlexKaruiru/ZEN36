using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221114045_AddOrganisation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "org_units",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_org_units", x => x.id);
                table.CheckConstraint("ck_org_units_code_upper", "code = upper(code)");
                table.ForeignKey(
                    name: "fk_org_units_org_units_parent_id",
                    column: x => x.parent_id,
                    principalSchema: "iam",
                    principalTable: "org_units",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "user_org_scopes",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                org_unit_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_user_org_scopes", x => x.id);
                table.ForeignKey(
                    name: "fk_user_org_scopes_org_units_org_unit_id",
                    column: x => x.org_unit_id,
                    principalSchema: "iam",
                    principalTable: "org_units",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_user_org_scopes_users_user_id",
                    column: x => x.user_id,
                    principalSchema: "iam",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_org_units_code",
            schema: "iam",
            table: "org_units",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_org_units_kind",
            schema: "iam",
            table: "org_units",
            column: "kind",
            unique: true,
            filter: "kind = 'Company'");

        migrationBuilder.CreateIndex(
            name: "ix_org_units_parent_id",
            schema: "iam",
            table: "org_units",
            column: "parent_id");

        migrationBuilder.CreateIndex(
            name: "ix_user_org_scopes_org_unit_id",
            schema: "iam",
            table: "user_org_scopes",
            column: "org_unit_id");

        migrationBuilder.CreateIndex(
            name: "ix_user_org_scopes_user_id_org_unit_id",
            schema: "iam",
            table: "user_org_scopes",
            columns: new[] { "user_id", "org_unit_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "user_org_scopes",
            schema: "iam");

        migrationBuilder.DropTable(
            name: "org_units",
            schema: "iam");
    }
}
