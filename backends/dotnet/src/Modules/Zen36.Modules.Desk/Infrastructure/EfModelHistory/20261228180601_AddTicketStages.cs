using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Desk.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261228180601_AddTicketStages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "stage_id",
            schema: "desk",
            table: "tickets",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "stage_since",
            schema: "desk",
            table: "tickets",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.CreateTable(
            name: "stages",
            schema: "desk",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stages", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_tickets_stage_id",
            schema: "desk",
            table: "tickets",
            column: "stage_id");

        migrationBuilder.AddForeignKey(
            name: "fk_tickets_ticket_stage_stage_id",
            schema: "desk",
            table: "tickets",
            column: "stage_id",
            principalSchema: "desk",
            principalTable: "stages",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_tickets_ticket_stage_stage_id",
            schema: "desk",
            table: "tickets");

        migrationBuilder.DropTable(
            name: "stages",
            schema: "desk");

        migrationBuilder.DropIndex(
            name: "ix_tickets_stage_id",
            schema: "desk",
            table: "tickets");

        migrationBuilder.DropColumn(
            name: "stage_id",
            schema: "desk",
            table: "tickets");

        migrationBuilder.DropColumn(
            name: "stage_since",
            schema: "desk",
            table: "tickets");
    }
}
