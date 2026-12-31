using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Pos.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231063753_AddHeldSales : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "held_sales",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                till_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                warehouse_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                client_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                note = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ended_shift_id = table.Column<Guid>(type: "uuid", nullable: true),
                ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ended_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_held_sales", x => x.id);
                table.CheckConstraint("ck_held_sales_ended", "(status = 'Held') = (ended_shift_id IS NULL) AND (status = 'Held') = (ended_at IS NULL) AND (status = 'Held') = (ended_by IS NULL)");
                table.ForeignKey(
                    name: "fk_held_sales_shifts_ended_shift_id",
                    column: x => x.ended_shift_id,
                    principalSchema: "pos",
                    principalTable: "shifts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_held_sales_shifts_shift_id",
                    column: x => x.shift_id,
                    principalSchema: "pos",
                    principalTable: "shifts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "held_sale_lines",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                held_sale_id = table.Column<Guid>(type: "uuid", nullable: false),
                line_no = table.Column<int>(type: "integer", nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                pack = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                tax_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                price_changed = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_held_sale_lines", x => x.id);
                table.CheckConstraint("ck_held_sale_lines_amounts", "quantity > 0 AND unit_price >= 0");
                table.ForeignKey(
                    name: "fk_held_sale_lines_held_sales_held_sale_id",
                    column: x => x.held_sale_id,
                    principalSchema: "pos",
                    principalTable: "held_sales",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_held_sale_lines_held_sale_id_line_no",
            schema: "pos",
            table: "held_sale_lines",
            columns: new[] { "held_sale_id", "line_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_held_sales_client_reference",
            schema: "pos",
            table: "held_sales",
            column: "client_reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_held_sales_ended_shift_id",
            schema: "pos",
            table: "held_sales",
            column: "ended_shift_id");

        migrationBuilder.CreateIndex(
            name: "ix_held_sales_shift_id",
            schema: "pos",
            table: "held_sales",
            column: "shift_id");

        migrationBuilder.CreateIndex(
            name: "ix_held_sales_warehouse_code_status",
            schema: "pos",
            table: "held_sales",
            columns: new[] { "warehouse_code", "status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "held_sale_lines",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "held_sales",
            schema: "pos");
    }
}
