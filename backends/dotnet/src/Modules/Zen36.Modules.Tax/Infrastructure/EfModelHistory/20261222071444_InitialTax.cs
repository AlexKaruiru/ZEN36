using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Tax.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261222071444_InitialTax : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "tax");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "tax",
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
            name: "etims_documents",
            schema: "tax",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                document_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                customer_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                customer_pin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                net = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                tax = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                control_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                signature = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_etims_documents", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "obligations",
            schema: "tax",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                due_day = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_obligations", x => x.id);
                table.UniqueConstraint("ak_obligations_code", x => x.code);
                table.CheckConstraint("ck_obligations_due_day", "due_day BETWEEN 1 AND 28");
            });

        migrationBuilder.CreateTable(
            name: "withholding_certificates",
            schema: "tax",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                direction = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                certificate_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                party_pin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                party_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                gross_amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                tax_withheld = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_withholding_certificates", x => x.id);
                table.CheckConstraint("ck_withholding_certificates_amounts", "gross_amount > 0 AND tax_withheld > 0 AND tax_withheld <= gross_amount");
            });

        migrationBuilder.CreateTable(
            name: "returns",
            schema: "tax",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                obligation_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                month = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                taxable_sales = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                zero_rated_sales = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                exempt_sales = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                output_tax = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                taxable_purchases = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                input_tax = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                withholding_credits = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                credit_brought_forward = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                payable = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                credit_carried_forward = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                acknowledgement_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                filed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                filed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                payment_reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                paid_on = table.Column<DateOnly>(type: "date", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_returns", x => x.id);
                table.CheckConstraint("ck_returns_period", "month BETWEEN 1 AND 12 AND payable >= 0 AND credit_carried_forward >= 0");
                table.ForeignKey(
                    name: "fk_returns_obligations_obligation_code",
                    column: x => x.obligation_code,
                    principalSchema: "tax",
                    principalTable: "obligations",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "tax",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "tax",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_etims_documents_document_number",
            schema: "tax",
            table: "etims_documents",
            column: "document_number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_etims_documents_status_date",
            schema: "tax",
            table: "etims_documents",
            columns: new[] { "status", "date" });

        migrationBuilder.CreateIndex(
            name: "ix_obligations_code",
            schema: "tax",
            table: "obligations",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_returns_obligation_code_year_month",
            schema: "tax",
            table: "returns",
            columns: new[] { "obligation_code", "year", "month" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_withholding_certificates_date",
            schema: "tax",
            table: "withholding_certificates",
            column: "date");

        migrationBuilder.CreateIndex(
            name: "ix_withholding_certificates_direction_certificate_no",
            schema: "tax",
            table: "withholding_certificates",
            columns: new[] { "direction", "certificate_no" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "tax");

        migrationBuilder.DropTable(
            name: "etims_documents",
            schema: "tax");

        migrationBuilder.DropTable(
            name: "returns",
            schema: "tax");

        migrationBuilder.DropTable(
            name: "withholding_certificates",
            schema: "tax");

        migrationBuilder.DropTable(
            name: "obligations",
            schema: "tax");
    }
}
