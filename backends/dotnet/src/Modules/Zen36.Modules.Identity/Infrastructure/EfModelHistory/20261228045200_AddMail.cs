using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228045200_AddMail : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "payment_details",
            schema: "iam",
            table: "company_details",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "mail_messages",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                recipients = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                reply_to = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                body = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                file_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                file = table.Column<byte[]>(type: "bytea", nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_mail_messages", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_mail_messages_created_at",
            schema: "iam",
            table: "mail_messages",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_mail_messages_reference",
            schema: "iam",
            table: "mail_messages",
            column: "reference");

        migrationBuilder.CreateIndex(
            name: "ix_mail_messages_waiting",
            schema: "iam",
            table: "mail_messages",
            column: "next_attempt_at",
            filter: "status = 'Queued'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "mail_messages",
            schema: "iam");

        migrationBuilder.DropColumn(
            name: "payment_details",
            schema: "iam",
            table: "company_details");
    }
}
