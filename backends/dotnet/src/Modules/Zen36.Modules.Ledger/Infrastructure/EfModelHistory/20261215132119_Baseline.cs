using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Ledger.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261215132119_Baseline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "ledger");

        migrationBuilder.CreateTable(
            name: "accounts",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_accounts", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                changed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                old_values = table.Column<string>(type: "jsonb", nullable: true),
                new_values = table.Column<string>(type: "jsonb", nullable: true),
                trace_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_log", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "journal_counters",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                last_number = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_journal_counters", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "journal_entries",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<long>(type: "bigint", nullable: false),
                entry_date = table.Column<DateOnly>(type: "date", nullable: false),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reverses_journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                reversed_by_journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                source_module = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_journal_entries", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "journal_lines",
            schema: "ledger",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                journal_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                debit = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                credit = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                memo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_journal_lines", x => x.id);
                table.CheckConstraint("ck_journal_lines_one_side", "(debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)");
                table.ForeignKey(
                    name: "fk_journal_lines_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "ledger",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_journal_lines_journal_entries_journal_entry_id",
                    column: x => x.journal_entry_id,
                    principalSchema: "ledger",
                    principalTable: "journal_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            schema: "ledger",
            table: "journal_counters",
            columns: new[] { "id", "last_number" },
            values: new object[] { 1, 0L });

        migrationBuilder.CreateIndex(
            name: "ix_accounts_code",
            schema: "ledger",
            table: "accounts",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "ledger",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "ledger",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_journal_entries_entry_date",
            schema: "ledger",
            table: "journal_entries",
            column: "entry_date");

        migrationBuilder.CreateIndex(
            name: "ix_journal_entries_number",
            schema: "ledger",
            table: "journal_entries",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_journal_lines_account_id",
            schema: "ledger",
            table: "journal_lines",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_journal_lines_journal_entry_id_line_no",
            schema: "ledger",
            table: "journal_lines",
            columns: new[] { "journal_entry_id", "line_no" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "journal_counters",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "journal_lines",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "accounts",
            schema: "ledger");

        migrationBuilder.DropTable(
            name: "journal_entries",
            schema: "ledger");
    }
}
