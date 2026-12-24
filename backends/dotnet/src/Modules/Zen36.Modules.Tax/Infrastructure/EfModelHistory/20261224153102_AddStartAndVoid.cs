using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Tax.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261224153102_AddStartAndVoid : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_withholding_certificates_direction_certificate_no",
            schema: "tax",
            table: "withholding_certificates");

        migrationBuilder.AddColumn<string>(
            name: "void_reason",
            schema: "tax",
            table: "withholding_certificates",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "voided_at",
            schema: "tax",
            table: "withholding_certificates",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "voided_by",
            schema: "tax",
            table: "withholding_certificates",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "starts_on",
            schema: "tax",
            table: "obligations",
            type: "date",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_withholding_certificates_direction_certificate_no",
            schema: "tax",
            table: "withholding_certificates",
            columns: new[] { "direction", "certificate_no" },
            unique: true,
            filter: "voided_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_withholding_certificates_direction_certificate_no",
            schema: "tax",
            table: "withholding_certificates");

        migrationBuilder.DropColumn(
            name: "void_reason",
            schema: "tax",
            table: "withholding_certificates");

        migrationBuilder.DropColumn(
            name: "voided_at",
            schema: "tax",
            table: "withholding_certificates");

        migrationBuilder.DropColumn(
            name: "voided_by",
            schema: "tax",
            table: "withholding_certificates");

        migrationBuilder.DropColumn(
            name: "starts_on",
            schema: "tax",
            table: "obligations");

        migrationBuilder.CreateIndex(
            name: "ix_withholding_certificates_direction_certificate_no",
            schema: "tax",
            table: "withholding_certificates",
            columns: new[] { "direction", "certificate_no" },
            unique: true);
    }
}
