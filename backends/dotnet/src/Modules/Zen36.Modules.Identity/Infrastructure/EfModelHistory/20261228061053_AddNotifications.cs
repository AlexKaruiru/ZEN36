using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Identity.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228061053_AddNotifications : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "file_name",
            schema: "iam",
            table: "mail_messages",
            type: "character varying(150)",
            maxLength: 150,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(150)",
            oldMaxLength: 150);

        migrationBuilder.AlterColumn<byte[]>(
            name: "file",
            schema: "iam",
            table: "mail_messages",
            type: "bytea",
            nullable: true,
            oldClrType: typeof(byte[]),
            oldType: "bytea");

        migrationBuilder.CreateTable(
            name: "notification_cursor",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                read_up_to = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_cursor", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "notification_preferences",
            schema: "iam",
            columns: table => new
            {
                user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                delivery = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_preferences", x => new { x.user_name, x.category });
            });

        migrationBuilder.CreateTable(
            name: "notifications",
            schema: "iam",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                record_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                record_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                number = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                actor = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                due = table.Column<DateOnly>(type: "date", nullable: true),
                path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                by_mail = table.Column<bool>(type: "boolean", nullable: false),
                mailed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notifications", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_notifications_created_at",
            schema: "iam",
            table: "notifications",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_key_user_name",
            schema: "iam",
            table: "notifications",
            columns: new[] { "key", "user_name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_notifications_unread",
            schema: "iam",
            table: "notifications",
            column: "user_name",
            filter: "read_at IS NULL AND closed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_user_name_created_at",
            schema: "iam",
            table: "notifications",
            columns: new[] { "user_name", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_notifications_user_name_mailed_at",
            schema: "iam",
            table: "notifications",
            columns: new[] { "user_name", "mailed_at" },
            filter: "by_mail");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_waiting",
            schema: "iam",
            table: "notifications",
            column: "record_key",
            filter: "kind = 'waiting' AND closed_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "notification_cursor",
            schema: "iam");

        migrationBuilder.DropTable(
            name: "notification_preferences",
            schema: "iam");

        migrationBuilder.DropTable(
            name: "notifications",
            schema: "iam");

        migrationBuilder.AlterColumn<string>(
            name: "file_name",
            schema: "iam",
            table: "mail_messages",
            type: "character varying(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(150)",
            oldMaxLength: 150,
            oldNullable: true);

        migrationBuilder.AlterColumn<byte[]>(
            name: "file",
            schema: "iam",
            table: "mail_messages",
            type: "bytea",
            nullable: false,
            defaultValue: new byte[0],
            oldClrType: typeof(byte[]),
            oldType: "bytea",
            oldNullable: true);
    }
}
