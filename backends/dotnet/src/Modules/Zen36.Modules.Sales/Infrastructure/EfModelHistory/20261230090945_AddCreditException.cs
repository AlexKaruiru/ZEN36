using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Sales.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230090945_AddCreditException : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "credit_exception",
            schema: "sales",
            table: "sales_orders",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "credit_exception",
            schema: "sales",
            table: "sales_orders");
    }
}
