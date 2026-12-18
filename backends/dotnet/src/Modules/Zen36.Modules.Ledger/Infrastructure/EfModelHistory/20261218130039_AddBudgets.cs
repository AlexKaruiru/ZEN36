using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261218130039_AddBudgets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "budgets",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                start_month = table.Column<DateOnly>(type: "date", nullable: false),
                months = table.Column<int>(type: "integer", nullable: false),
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
                table.PrimaryKey("pk_budgets", x => x.id);
                table.CheckConstraint("ck_budgets_period", "months BETWEEN 1 AND 24 AND EXTRACT(DAY FROM start_month) = 1");
            });

        migrationBuilder.CreateTable(
            name: "budget_lines",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                budget_id = table.Column<Guid>(type: "uuid", nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                month_index = table.Column<int>(type: "integer", nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_budget_lines", x => x.id);
                table.CheckConstraint("ck_budget_lines_values", "month_index BETWEEN 0 AND 23 AND amount >= 0");
                table.ForeignKey(
                    name: "fk_budget_lines_budgets_budget_id",
                    column: x => x.budget_id,
                    principalSchema: "ledger",
                    principalTable: "budgets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_budget_lines_budget_id_account_code_month_index",
            schema: "ledger",
            table: "budget_lines",
            columns: new[] { "budget_id", "account_code", "month_index" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_budgets_code",
            schema: "ledger",
            table: "budgets",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "budget_lines",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "budgets",
            schema: "ledger");
    }
}
