using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Crm.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221071948_InitialCrm : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "crm");

        migrationBuilder.CreateTable(
            name: "accounts",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                industry = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                website = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                owner = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                customer_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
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
            schema: "crm",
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
            name: "document_counters",
            schema: "crm",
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
            name: "contacts",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: true),
                full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                job_title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contacts", x => x.id);
                table.ForeignKey(
                    name: "fk_contacts_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "crm",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "opportunities",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                currency_code = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                stage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                probability = table.Column<int>(type: "integer", nullable: false),
                expected_close = table.Column<DateOnly>(type: "date", nullable: true),
                owner = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                closed_on = table.Column<DateOnly>(type: "date", nullable: true),
                lost_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_opportunities", x => x.id);
                table.CheckConstraint("ck_opportunities_amount", "amount >= 0 AND probability BETWEEN 0 AND 100");
                table.CheckConstraint("ck_opportunities_closed", "(stage IN ('Won', 'Lost')) = (closed_on IS NOT NULL)");
                table.ForeignKey(
                    name: "fk_opportunities_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "crm",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "tickets",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                account_id = table.Column<Guid>(type: "uuid", nullable: true),
                contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                assigned_to = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                resolution = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tickets", x => x.id);
                table.CheckConstraint("ck_tickets_resolved", "(status IN ('Resolved', 'Closed')) = (resolved_at IS NOT NULL AND resolution IS NOT NULL)");
                table.ForeignKey(
                    name: "fk_tickets_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "crm",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tickets_contacts_contact_id",
                    column: x => x.contact_id,
                    principalSchema: "crm",
                    principalTable: "contacts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "leads",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                company = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                owner = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                estimated_value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                disqualify_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                account_id = table.Column<Guid>(type: "uuid", nullable: true),
                contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                opportunity_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_leads", x => x.id);
                table.CheckConstraint("ck_leads_converted", "(status = 'Converted') = (account_id IS NOT NULL AND contact_id IS NOT NULL)");
                table.CheckConstraint("ck_leads_value", "estimated_value IS NULL OR estimated_value >= 0");
                table.ForeignKey(
                    name: "fk_leads_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "crm",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_leads_contacts_contact_id",
                    column: x => x.contact_id,
                    principalSchema: "crm",
                    principalTable: "contacts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_leads_opportunities_opportunity_id",
                    column: x => x.opportunity_id,
                    principalSchema: "crm",
                    principalTable: "opportunities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "opportunity_stage_changes",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_stage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                to_stage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                changed_on = table.Column<DateOnly>(type: "date", nullable: false),
                note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_opportunity_stage_changes", x => x.id);
                table.ForeignKey(
                    name: "fk_opportunity_stage_changes_opportunities_opportunity_id",
                    column: x => x.opportunity_id,
                    principalSchema: "crm",
                    principalTable: "opportunities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ticket_comments",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                is_internal = table.Column<bool>(type: "boolean", nullable: false),
                written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ticket_comments", x => x.id);
                table.ForeignKey(
                    name: "fk_ticket_comments_tickets_ticket_id",
                    column: x => x.ticket_id,
                    principalSchema: "crm",
                    principalTable: "tickets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "activities",
            schema: "crm",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                due_on = table.Column<DateOnly>(type: "date", nullable: true),
                assigned_to = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                account_id = table.Column<Guid>(type: "uuid", nullable: true),
                opportunity_id = table.Column<Guid>(type: "uuid", nullable: true),
                done_on = table.Column<DateOnly>(type: "date", nullable: true),
                outcome = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_activities", x => x.id);
                table.CheckConstraint("ck_activities_one_target", "num_nonnulls(lead_id, account_id, opportunity_id) = 1");
                table.ForeignKey(
                    name: "fk_activities_accounts_account_id",
                    column: x => x.account_id,
                    principalSchema: "crm",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_activities_leads_lead_id",
                    column: x => x.lead_id,
                    principalSchema: "crm",
                    principalTable: "leads",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_activities_opportunities_opportunity_id",
                    column: x => x.opportunity_id,
                    principalSchema: "crm",
                    principalTable: "opportunities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_accounts_customer_code",
            schema: "crm",
            table: "accounts",
            column: "customer_code");

        migrationBuilder.CreateIndex(
            name: "ix_accounts_name",
            schema: "crm",
            table: "accounts",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_activities_account_id",
            schema: "crm",
            table: "activities",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_activities_assigned_to_done_on",
            schema: "crm",
            table: "activities",
            columns: new[] { "assigned_to", "done_on" });

        migrationBuilder.CreateIndex(
            name: "ix_activities_lead_id",
            schema: "crm",
            table: "activities",
            column: "lead_id");

        migrationBuilder.CreateIndex(
            name: "ix_activities_opportunity_id",
            schema: "crm",
            table: "activities",
            column: "opportunity_id");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "crm",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "crm",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contacts_account_id",
            schema: "crm",
            table: "contacts",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_contacts_email",
            schema: "crm",
            table: "contacts",
            column: "email");

        migrationBuilder.CreateIndex(
            name: "ix_leads_account_id",
            schema: "crm",
            table: "leads",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_leads_contact_id",
            schema: "crm",
            table: "leads",
            column: "contact_id");

        migrationBuilder.CreateIndex(
            name: "ix_leads_number",
            schema: "crm",
            table: "leads",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_leads_opportunity_id",
            schema: "crm",
            table: "leads",
            column: "opportunity_id");

        migrationBuilder.CreateIndex(
            name: "ix_leads_status",
            schema: "crm",
            table: "leads",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ix_opportunities_account_id_stage",
            schema: "crm",
            table: "opportunities",
            columns: new[] { "account_id", "stage" });

        migrationBuilder.CreateIndex(
            name: "ix_opportunities_number",
            schema: "crm",
            table: "opportunities",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_opportunity_stage_changes_opportunity_id",
            schema: "crm",
            table: "opportunity_stage_changes",
            column: "opportunity_id");

        migrationBuilder.CreateIndex(
            name: "ix_ticket_comments_ticket_id",
            schema: "crm",
            table: "ticket_comments",
            column: "ticket_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_account_id",
            schema: "crm",
            table: "tickets",
            column: "account_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_contact_id",
            schema: "crm",
            table: "tickets",
            column: "contact_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_number",
            schema: "crm",
            table: "tickets",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_tickets_status_due_at",
            schema: "crm",
            table: "tickets",
            columns: new[] { "status", "due_at" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "activities",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "opportunity_stage_changes",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "ticket_comments",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "leads",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "tickets",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "opportunities",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "contacts",
            schema: "crm");

        migrationBuilder.DropTable(
            name: "accounts",
            schema: "crm");
    }
}
