using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Projects.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261229155554_RebillRejected : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "rejected_on",
            schema: "prj",
            table: "invoices",
            type: "date",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "rejected_on",
            schema: "prj",
            table: "invoices");
    }
}
