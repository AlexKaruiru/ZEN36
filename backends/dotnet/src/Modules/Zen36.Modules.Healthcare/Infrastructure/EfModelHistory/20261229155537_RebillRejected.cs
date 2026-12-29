using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Healthcare.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261229155537_RebillRejected : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_visit_invoices_visit_id_party",
            schema: "hms",
            table: "visit_invoices");

        migrationBuilder.AddColumn<DateOnly>(
            name: "rejected_on",
            schema: "hms",
            table: "visit_invoices",
            type: "date",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_visit_invoices_visit_id_party",
            schema: "hms",
            table: "visit_invoices",
            columns: new[] { "visit_id", "party" },
            unique: true,
            filter: "rejected_on IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_visit_invoices_visit_id_party",
            schema: "hms",
            table: "visit_invoices");

        migrationBuilder.DropColumn(
            name: "rejected_on",
            schema: "hms",
            table: "visit_invoices");

        migrationBuilder.CreateIndex(
            name: "ix_visit_invoices_visit_id_party",
            schema: "hms",
            table: "visit_invoices",
            columns: new[] { "visit_id", "party" },
            unique: true);
    }
}
