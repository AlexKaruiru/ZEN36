using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261216065311_AddPostingRules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "posting_rules",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_posting_rules", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "posting_rule_lines",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                posting_rule_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                side = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount_key = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                memo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_posting_rule_lines", x => x.id);
                table.ForeignKey(
                    name: "fk_posting_rule_lines_posting_rules_posting_rule_id",
                    column: x => x.posting_rule_id,
                    principalSchema: "ledger",
                    principalTable: "posting_rules",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_posting_rule_lines_posting_rule_id_line_no",
            schema: "ledger",
            table: "posting_rule_lines",
            columns: new[] { "posting_rule_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_posting_rules_code",
            schema: "ledger",
            table: "posting_rules",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "posting_rule_lines",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "posting_rules",
            schema: "ledger");
    }
}
