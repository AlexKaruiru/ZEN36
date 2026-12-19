using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Inventory.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261219075235_InitialInventory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "inv");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                changed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                old_values = table.Column<string>(type: "jsonb", nullable: true),
                new_values = table.Column<string>(type: "jsonb", nullable: true),
                trace_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_log", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "document_counters",
            schema: "inv",
            columns: table => new
            {
                series = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                last_number = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_document_counters", x => x.series);
            });

        migrationBuilder.CreateTable(
            name: "items",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                inventory_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                adjustment_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reorder_level = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_items", x => x.id);
                table.CheckConstraint("ck_items_reorder_level", "reorder_level IS NULL OR reorder_level >= 0");
            });

        migrationBuilder.CreateTable(
            name: "warehouses",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_warehouses", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "stock_balances",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                last_move_date = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_balances", x => x.id);
                table.CheckConstraint("ck_stock_balances_not_negative", "quantity >= 0 AND value >= 0 AND (quantity > 0 OR value = 0)");
                table.ForeignKey(
                    name: "fk_stock_balances_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_balances_warehouses_warehouse_id",
                    column: x => x.warehouse_id,
                    principalSchema: "inv",
                    principalTable: "warehouses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "stock_documents",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                warehouse_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                to_warehouse_id = table.Column<Guid>(type: "uuid", nullable: true),
                to_warehouse_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                contra_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                total_value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                journal_id = table.Column<Guid>(type: "uuid", nullable: true),
                posted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                posting_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_documents", x => x.id);
                table.CheckConstraint("ck_stock_documents_contra", "(kind IN ('Receipt', 'Issue')) = (contra_account_code IS NOT NULL)");
                table.CheckConstraint("ck_stock_documents_posted", "posted_at IS NULL OR total_value IS NOT NULL");
                table.CheckConstraint("ck_stock_documents_transfer", "(kind = 'Transfer') = (to_warehouse_id IS NOT NULL) AND (to_warehouse_id IS NULL OR to_warehouse_id <> warehouse_id)");
                table.ForeignKey(
                    name: "fk_stock_documents_warehouses_to_warehouse_id",
                    column: x => x.to_warehouse_id,
                    principalSchema: "inv",
                    principalTable: "warehouses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_documents_warehouses_warehouse_id",
                    column: x => x.warehouse_id,
                    principalSchema: "inv",
                    principalTable: "warehouses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "stock_document_lines",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                document_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_cost = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: true),
                quantity_change = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_document_lines", x => x.id);
                table.CheckConstraint("ck_stock_document_lines_amounts", "quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0)");
                table.ForeignKey(
                    name: "fk_stock_document_lines_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_document_lines_stock_documents_document_id",
                    column: x => x.document_id,
                    principalSchema: "inv",
                    principalTable: "stock_documents",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stock_moves",
            schema: "inv",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                document_id = table.Column<Guid>(type: "uuid", nullable: false),
                document_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                item_id = table.Column<Guid>(type: "uuid", nullable: false),
                warehouse_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                quantity_after = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                value_after = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_moves", x => x.id);
                table.CheckConstraint("ck_stock_moves_after", "quantity <> 0 AND quantity_after >= 0 AND value_after >= 0");
                table.ForeignKey(
                    name: "fk_stock_moves_items_item_id",
                    column: x => x.item_id,
                    principalSchema: "inv",
                    principalTable: "items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_moves_stock_documents_document_id",
                    column: x => x.document_id,
                    principalSchema: "inv",
                    principalTable: "stock_documents",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_stock_moves_warehouses_warehouse_id",
                    column: x => x.warehouse_id,
                    principalSchema: "inv",
                    principalTable: "warehouses",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "inv",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "inv",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_items_code",
            schema: "inv",
            table: "items",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_stock_balances_item_id_warehouse_id",
            schema: "inv",
            table: "stock_balances",
            columns: new[] { "item_id", "warehouse_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_stock_balances_warehouse_id",
            schema: "inv",
            table: "stock_balances",
            column: "warehouse_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_document_lines_document_id_item_id",
            schema: "inv",
            table: "stock_document_lines",
            columns: new[] { "document_id", "item_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_stock_document_lines_item_id",
            schema: "inv",
            table: "stock_document_lines",
            column: "item_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_documents_kind_date",
            schema: "inv",
            table: "stock_documents",
            columns: new[] { "kind", "date" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_documents_number",
            schema: "inv",
            table: "stock_documents",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_stock_documents_to_warehouse_id",
            schema: "inv",
            table: "stock_documents",
            column: "to_warehouse_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_documents_warehouse_id",
            schema: "inv",
            table: "stock_documents",
            column: "warehouse_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_moves_document_id",
            schema: "inv",
            table: "stock_moves",
            column: "document_id");

        migrationBuilder.CreateIndex(
            name: "ix_stock_moves_item_id_warehouse_id_date",
            schema: "inv",
            table: "stock_moves",
            columns: new[] { "item_id", "warehouse_id", "date" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_moves_warehouse_id",
            schema: "inv",
            table: "stock_moves",
            column: "warehouse_id");

        migrationBuilder.CreateIndex(
            name: "ix_warehouses_code",
            schema: "inv",
            table: "warehouses",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "document_counters",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "stock_balances",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "stock_document_lines",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "stock_moves",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "items",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "stock_documents",
            schema: "inv");

        migrationBuilder.DropTable(
            name: "warehouses",
            schema: "inv");
    }
}
