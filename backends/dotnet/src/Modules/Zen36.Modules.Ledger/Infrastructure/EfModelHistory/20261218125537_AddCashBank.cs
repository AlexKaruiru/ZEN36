using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261218125537_AddCashBank : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "bank_accounts",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                bank_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                account_number_last4 = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                gl_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bank_accounts", x => x.id);
                table.CheckConstraint("ck_bank_accounts_last4", "account_number_last4 IS NULL OR account_number_last4 ~ '^[0-9]{4}$'");
                table.ForeignKey(
                    name: "fk_bank_accounts_currencies_currency_code",
                    column: x => x.currency_code,
                    principalSchema: "ledger",
                    principalTable: "currencies",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "bank_entries",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                bank_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                bank_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                entry_date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                counter_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                to_bank_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                table.PrimaryKey("pk_bank_entries", x => x.id);
                table.CheckConstraint("ck_bank_entries_amount", "amount > 0");
                table.CheckConstraint("ck_bank_entries_kind", "kind IN ('Receipt','Payment','Transfer') AND (kind = 'Transfer') = (to_bank_account_code IS NOT NULL)");
                table.ForeignKey(
                    name: "fk_bank_entries_bank_accounts_bank_account_id",
                    column: x => x.bank_account_id,
                    principalSchema: "ledger",
                    principalTable: "bank_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "bank_statement_lines",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                bank_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_date = table.Column<DateOnly>(type: "date", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                matched_journal_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bank_statement_lines", x => x.id);
                table.CheckConstraint("ck_bank_statement_lines_amount", "amount <> 0");
                table.ForeignKey(
                    name: "fk_bank_statement_lines_bank_accounts_bank_account_id",
                    column: x => x.bank_account_id,
                    principalSchema: "ledger",
                    principalTable: "bank_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_bank_statement_lines_journal_line_matched_journal_line_id",
                    column: x => x.matched_journal_line_id,
                    principalSchema: "ledger",
                    principalTable: "journal_lines",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_bank_accounts_code",
            schema: "ledger",
            table: "bank_accounts",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_bank_accounts_currency_code",
            schema: "ledger",
            table: "bank_accounts",
            column: "currency_code");

        migrationBuilder.CreateIndex(
            name: "ix_bank_accounts_gl_account_code",
            schema: "ledger",
            table: "bank_accounts",
            column: "gl_account_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_bank_entries_bank_account_id_entry_date",
            schema: "ledger",
            table: "bank_entries",
            columns: new[] { "bank_account_id", "entry_date" });

        migrationBuilder.CreateIndex(
            name: "ix_bank_entries_number",
            schema: "ledger",
            table: "bank_entries",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_bank_statement_lines_bank_account_id_line_date",
            schema: "ledger",
            table: "bank_statement_lines",
            columns: new[] { "bank_account_id", "line_date" });

        migrationBuilder.CreateIndex(
            name: "ix_bank_statement_lines_matched_journal_line_id",
            schema: "ledger",
            table: "bank_statement_lines",
            column: "matched_journal_line_id",
            unique: true,
            filter: "matched_journal_line_id IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "bank_entries",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "bank_statement_lines",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "bank_accounts",
            schema: "ledger");
    }
}
