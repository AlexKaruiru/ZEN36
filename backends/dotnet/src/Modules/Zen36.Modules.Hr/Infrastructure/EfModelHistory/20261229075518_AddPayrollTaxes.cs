using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Hr.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261229075518_AddPayrollTaxes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_pay_item_rates_values",
            schema: "hr",
            table: "pay_item_rates");

        migrationBuilder.AddColumn<string>(
            name: "tax",
            schema: "hr",
            table: "pay_items",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "amount",
            schema: "hr",
            table: "pay_item_rates",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "minimum",
            schema: "hr",
            table: "pay_item_rates",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "id_number",
            schema: "hr",
            table: "employees",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "kra_pin",
            schema: "hr",
            table: "employees",
            type: "character varying(11)",
            maxLength: 11,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "nssf_number",
            schema: "hr",
            table: "employees",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "sha_number",
            schema: "hr",
            table: "employees",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_pay_item_rates_values",
            schema: "hr",
            table: "pay_item_rates",
            sql: "(rate IS NULL OR rate BETWEEN 0 AND 100) AND (cap IS NULL OR cap >= 0) AND (relief IS NULL OR relief >= 0) AND (minimum IS NULL OR minimum >= 0) AND (amount IS NULL OR amount > 0)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_pay_item_rates_values",
            schema: "hr",
            table: "pay_item_rates");

        migrationBuilder.DropColumn(
            name: "tax",
            schema: "hr",
            table: "pay_items");

        migrationBuilder.DropColumn(
            name: "amount",
            schema: "hr",
            table: "pay_item_rates");

        migrationBuilder.DropColumn(
            name: "minimum",
            schema: "hr",
            table: "pay_item_rates");

        migrationBuilder.DropColumn(
            name: "id_number",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "kra_pin",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "nssf_number",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "sha_number",
            schema: "hr",
            table: "employees");

        migrationBuilder.AddCheckConstraint(
            name: "ck_pay_item_rates_values",
            schema: "hr",
            table: "pay_item_rates",
            sql: "(rate IS NULL OR rate BETWEEN 0 AND 100) AND (cap IS NULL OR cap >= 0) AND (relief IS NULL OR relief >= 0)");
    }
}
