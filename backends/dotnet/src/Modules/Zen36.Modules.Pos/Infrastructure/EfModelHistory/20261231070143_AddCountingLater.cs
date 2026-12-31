using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Pos.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231070143_AddCountingLater : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ended_at",
            schema: "pos",
            table: "shifts",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_shifts_ended",
            schema: "pos",
            table: "shifts",
            sql: "status <> 'Counting' OR ended_at IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_shifts_ended",
            schema: "pos",
            table: "shifts");

        migrationBuilder.DropColumn(
            name: "ended_at",
            schema: "pos",
            table: "shifts");
    }
}
