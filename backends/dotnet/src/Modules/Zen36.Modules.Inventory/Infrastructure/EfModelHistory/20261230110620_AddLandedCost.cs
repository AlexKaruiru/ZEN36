using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230110620_AddLandedCost : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_moves_after",
            schema: "inv",
            table: "stock_moves");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_documents_contra",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines");

        migrationBuilder.AddColumn<string>(
            name: "sold_account_code",
            schema: "inv",
            table: "stock_documents",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "added_cost",
            schema: "inv",
            table: "stock_document_lines",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "weight",
            schema: "inv",
            table: "items",
            type: "numeric(19,6)",
            precision: 19,
            scale: 6,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_moves_after",
            schema: "inv",
            table: "stock_moves",
            sql: "(quantity <> 0) = (kind <> 'CostChange') AND quantity_after >= 0 AND value_after >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_documents_contra",
            schema: "inv",
            table: "stock_documents",
            sql: "(kind IN ('Receipt', 'Issue', 'CostChange')) = (contra_account_code IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines",
            sql: "quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0) AND (added_cost IS NULL OR added_cost >= 0)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_moves_after",
            schema: "inv",
            table: "stock_moves");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_documents_contra",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines");

        migrationBuilder.DropColumn(
            name: "sold_account_code",
            schema: "inv",
            table: "stock_documents");

        migrationBuilder.DropColumn(
            name: "added_cost",
            schema: "inv",
            table: "stock_document_lines");

        migrationBuilder.DropColumn(
            name: "weight",
            schema: "inv",
            table: "items");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_moves_after",
            schema: "inv",
            table: "stock_moves",
            sql: "quantity <> 0 AND quantity_after >= 0 AND value_after >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_documents_contra",
            schema: "inv",
            table: "stock_documents",
            sql: "(kind IN ('Receipt', 'Issue')) = (contra_account_code IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_stock_document_lines_amounts",
            schema: "inv",
            table: "stock_document_lines",
            sql: "quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0)");
    }
}
