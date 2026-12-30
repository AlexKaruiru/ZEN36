using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Hr.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230085210_AddContractFiles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "contract_files",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contract_files", x => x.id);
                table.CheckConstraint("ck_contract_files_template_named", "(contract_id IS NULL) = (name IS NOT NULL) AND size_bytes > 0");
                table.ForeignKey(
                    name: "fk_contract_files_staff_contract_contract_id",
                    column: x => x.contract_id,
                    principalSchema: "hr",
                    principalTable: "staff_contracts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_contract_files_contract_id",
            schema: "hr",
            table: "contract_files",
            column: "contract_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "contract_files",
            schema: "hr");
    }
}
