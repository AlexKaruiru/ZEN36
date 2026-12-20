using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Legal.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219094540_InitialLegal : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "legal");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "legal",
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
            name: "cases",
            schema: "legal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                case_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                forum = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                court_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                opposing_party = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                our_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                counsel = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                exposure = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                opened_on = table.Column<DateOnly>(type: "date", nullable: false),
                closed_on = table.Column<DateOnly>(type: "date", nullable: true),
                outcome = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_cases", x => x.id);
                table.CheckConstraint("ck_cases_dates", "closed_on IS NULL OR closed_on >= opened_on");
            });

        migrationBuilder.CreateTable(
            name: "contracts",
            schema: "legal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                counterparty = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                contract_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                owner = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: true),
                notice_days = table.Column<int>(type: "integer", nullable: false),
                auto_renew = table.Column<bool>(type: "boolean", nullable: false),
                renewal_term_months = table.Column<int>(type: "integer", nullable: true),
                terminated_on = table.Column<DateOnly>(type: "date", nullable: true),
                termination_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                table.PrimaryKey("pk_contracts", x => x.id);
                table.CheckConstraint("ck_contracts_dates", "end_date IS NULL OR end_date >= start_date");
                table.CheckConstraint("ck_contracts_terms", "notice_days BETWEEN 0 AND 3650 AND (value IS NULL OR value >= 0) AND (NOT auto_renew OR (end_date IS NOT NULL AND renewal_term_months BETWEEN 1 AND 120))");
            });

        migrationBuilder.CreateTable(
            name: "document_counters",
            schema: "legal",
            columns: table => new
            {
                series = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                last_number = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_document_counters", x => x.series);
            });

        migrationBuilder.CreateTable(
            name: "obligations",
            schema: "legal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                authority = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                owner = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                frequency = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                next_due_date = table.Column<DateOnly>(type: "date", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_obligations", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "case_events",
            schema: "legal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                case_id = table.Column<Guid>(type: "uuid", nullable: false),
                event_date = table.Column<DateOnly>(type: "date", nullable: false),
                description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                next_action_on = table.Column<DateOnly>(type: "date", nullable: true),
                next_action = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_case_events", x => x.id);
                table.ForeignKey(
                    name: "fk_case_events_cases_case_id",
                    column: x => x.case_id,
                    principalSchema: "legal",
                    principalTable: "cases",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "contract_renewals",
            schema: "legal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                previous_end_date = table.Column<DateOnly>(type: "date", nullable: false),
                new_end_date = table.Column<DateOnly>(type: "date", nullable: false),
                note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contract_renewals", x => x.id);
                table.CheckConstraint("ck_contract_renewals_dates", "new_end_date > previous_end_date");
                table.ForeignKey(
                    name: "fk_contract_renewals_contracts_contract_id",
                    column: x => x.contract_id,
                    principalSchema: "legal",
                    principalTable: "contracts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "legal_fees",
            schema: "legal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                case_id = table.Column<Guid>(type: "uuid", nullable: true),
                contract_id = table.Column<Guid>(type: "uuid", nullable: true),
                supplier_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                supplier_invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                invoice_date = table.Column<DateOnly>(type: "date", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                expense_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                bill_id = table.Column<Guid>(type: "uuid", nullable: false),
                bill_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                gross_total = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_legal_fees", x => x.id);
                table.CheckConstraint("ck_legal_fees_amount", "amount > 0");
                table.CheckConstraint("ck_legal_fees_target", "(case_id IS NULL) <> (contract_id IS NULL)");
                table.ForeignKey(
                    name: "fk_legal_fees_cases_case_id",
                    column: x => x.case_id,
                    principalSchema: "legal",
                    principalTable: "cases",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_legal_fees_contracts_contract_id",
                    column: x => x.contract_id,
                    principalSchema: "legal",
                    principalTable: "contracts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "obligation_completions",
            schema: "legal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                obligation_id = table.Column<Guid>(type: "uuid", nullable: false),
                due_date = table.Column<DateOnly>(type: "date", nullable: false),
                completed_on = table.Column<DateOnly>(type: "date", nullable: false),
                note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                evidence_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_obligation_completions", x => x.id);
                table.ForeignKey(
                    name: "fk_obligation_completions_obligations_obligation_id",
                    column: x => x.obligation_id,
                    principalSchema: "legal",
                    principalTable: "obligations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "legal",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "legal",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_case_events_case_id",
            schema: "legal",
            table: "case_events",
            column: "case_id");

        migrationBuilder.CreateIndex(
            name: "ix_case_events_next_action_on",
            schema: "legal",
            table: "case_events",
            column: "next_action_on");

        migrationBuilder.CreateIndex(
            name: "ix_cases_number",
            schema: "legal",
            table: "cases",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_contract_renewals_contract_id",
            schema: "legal",
            table: "contract_renewals",
            column: "contract_id");

        migrationBuilder.CreateIndex(
            name: "ix_contracts_end_date",
            schema: "legal",
            table: "contracts",
            column: "end_date");

        migrationBuilder.CreateIndex(
            name: "ix_contracts_number",
            schema: "legal",
            table: "contracts",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_legal_fees_bill_id",
            schema: "legal",
            table: "legal_fees",
            column: "bill_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_legal_fees_case_id",
            schema: "legal",
            table: "legal_fees",
            column: "case_id");

        migrationBuilder.CreateIndex(
            name: "ix_legal_fees_contract_id",
            schema: "legal",
            table: "legal_fees",
            column: "contract_id");

        migrationBuilder.CreateIndex(
            name: "ix_legal_fees_number",
            schema: "legal",
            table: "legal_fees",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_legal_fees_supplier_code_supplier_invoice_number",
            schema: "legal",
            table: "legal_fees",
            columns: new[] { "supplier_code", "supplier_invoice_number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_obligation_completions_obligation_id_due_date",
            schema: "legal",
            table: "obligation_completions",
            columns: new[] { "obligation_id", "due_date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_obligations_next_due_date",
            schema: "legal",
            table: "obligations",
            column: "next_due_date");

        migrationBuilder.CreateIndex(
            name: "ix_obligations_number",
            schema: "legal",
            table: "obligations",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "case_events",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "contract_renewals",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "legal_fees",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "obligation_completions",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "cases",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "contracts",
            schema: "legal");

        migrationBuilder.DropTable(
            name: "obligations",
            schema: "legal");
    }
}
