using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Procurement.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261230071711_AddBatches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "goods_receipt_batches",
            schema: "proc",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                line_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_goods_receipt_batches", x => x.id);
                table.CheckConstraint("ck_goods_receipt_batches_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "fk_goods_receipt_batches_goods_receipt_lines_line_id",
                    column: x => x.line_id,
                    principalSchema: "proc",
                    principalTable: "goods_receipt_lines",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_goods_receipt_batches_line_id_code",
            schema: "proc",
            table: "goods_receipt_batches",
            columns: new[] { "line_id", "code" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "goods_receipt_batches",
            schema: "proc");
    }
}
