using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Desk.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228173459_InitialDesk : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "desk");

        migrationBuilder.CreateSequence(
            name: "ticket_numbers",
            schema: "desk");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "desk",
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
            name: "categories",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                escalate_to = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_categories", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "closed_days",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_closed_days", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "severity_levels",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                meaning = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                answer_hours = table.Column<int>(type: "integer", nullable: false),
                resolve_hours = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_severity_levels", x => x.id);
                table.CheckConstraint("ck_severity_levels_hours", "answer_hours >= 1 AND resolve_hours >= answer_hours");
            });

        migrationBuilder.CreateTable(
            name: "working_days",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                day = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                from_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                to_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_working_days", x => x.id);
                table.CheckConstraint("ck_working_days_times", "(from_time IS NULL AND to_time IS NULL) OR from_time < to_time");
            });

        migrationBuilder.CreateTable(
            name: "tickets",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: true),
                category_id = table.Column<Guid>(type: "uuid", nullable: false),
                severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                assigned_to = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                answer_by = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                answered_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                answer_minutes = table.Column<int>(type: "integer", nullable: true),
                answer_late_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                escalated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                resolved_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                resolution = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: true),
                resolve_minutes = table.Column<int>(type: "integer", nullable: true),
                reopen_count = table.Column<int>(type: "integer", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tickets", x => x.id);
                table.ForeignKey(
                    name: "fk_tickets_categories_category_id",
                    column: x => x.category_id,
                    principalSchema: "desk",
                    principalTable: "categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ticket_comments",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                body = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                written_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ticket_comments", x => x.id);
                table.ForeignKey(
                    name: "fk_ticket_comments_ticket_ticket_id",
                    column: x => x.ticket_id,
                    principalSchema: "desk",
                    principalTable: "tickets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ticket_events",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                done_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                from_value = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                to_value = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ticket_events", x => x.id);
                table.ForeignKey(
                    name: "fk_ticket_events_tickets_ticket_id",
                    column: x => x.ticket_id,
                    principalSchema: "desk",
                    principalTable: "tickets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ticket_files",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ticket_id = table.Column<Guid>(type: "uuid", nullable: false),
                comment_id = table.Column<Guid>(type: "uuid", nullable: true),
                file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                added_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_ticket_files", x => x.id);
                table.ForeignKey(
                    name: "fk_ticket_files_ticket_comments_comment_id",
                    column: x => x.comment_id,
                    principalSchema: "desk",
                    principalTable: "ticket_comments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_ticket_files_tickets_ticket_id",
                    column: x => x.ticket_id,
                    principalSchema: "desk",
                    principalTable: "tickets",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "desk",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "desk",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_categories_name",
            schema: "desk",
            table: "categories",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_closed_days_date",
            schema: "desk",
            table: "closed_days",
            column: "date");

        migrationBuilder.CreateIndex(
            name: "ix_severity_levels_severity",
            schema: "desk",
            table: "severity_levels",
            column: "severity",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_ticket_comments_ticket_id",
            schema: "desk",
            table: "ticket_comments",
            column: "ticket_id");

        migrationBuilder.CreateIndex(
            name: "ix_ticket_events_done_at",
            schema: "desk",
            table: "ticket_events",
            column: "done_at");

        migrationBuilder.CreateIndex(
            name: "ix_ticket_events_ticket_id",
            schema: "desk",
            table: "ticket_events",
            column: "ticket_id");

        migrationBuilder.CreateIndex(
            name: "ix_ticket_events_to_value",
            schema: "desk",
            table: "ticket_events",
            column: "to_value");

        migrationBuilder.CreateIndex(
            name: "ix_ticket_files_comment_id",
            schema: "desk",
            table: "ticket_files",
            column: "comment_id");

        migrationBuilder.CreateIndex(
            name: "ix_ticket_files_ticket_id",
            schema: "desk",
            table: "ticket_files",
            column: "ticket_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_assigned_to",
            schema: "desk",
            table: "tickets",
            column: "assigned_to");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_category_id",
            schema: "desk",
            table: "tickets",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_created_by",
            schema: "desk",
            table: "tickets",
            column: "created_by");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_due_at",
            schema: "desk",
            table: "tickets",
            column: "due_at",
            filter: "resolved_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_number",
            schema: "desk",
            table: "tickets",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_tickets_opened_at",
            schema: "desk",
            table: "tickets",
            column: "opened_at");

        migrationBuilder.CreateIndex(
            name: "ix_tickets_resolved_at",
            schema: "desk",
            table: "tickets",
            column: "resolved_at");

        migrationBuilder.CreateIndex(
            name: "ix_working_days_day",
            schema: "desk",
            table: "working_days",
            column: "day",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "closed_days",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "severity_levels",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "ticket_events",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "ticket_files",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "working_days",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "ticket_comments",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "tickets",
            schema: "desk");

        migrationBuilder.DropTable(
            name: "categories",
            schema: "desk");

        migrationBuilder.DropSequence(
            name: "ticket_numbers",
            schema: "desk");
    }
}
