using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Pos.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261231072559_AddCashMovements : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "cash_in",
            schema: "pos",
            table: "shifts",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "cash_out",
            schema: "pos",
            table: "shifts",
            type: "numeric(19,4)",
            precision: 19,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.CreateTable(
            name: "cash_movements",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                client_reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                reason_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reason_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                void_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_cash_movements", x => x.id);
                table.CheckConstraint("ck_cash_movements_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_cash_movements_shifts_shift_id",
                    column: x => x.shift_id,
                    principalSchema: "pos",
                    principalTable: "shifts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "cash_reasons",
            schema: "pos",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                direction = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                limit = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_cash_reasons", x => x.id);
                table.CheckConstraint("ck_cash_reasons_limit", "\"limit\" > 0");
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_shifts_cash_moved",
            schema: "pos",
            table: "shifts",
            sql: "cash_in >= 0 AND cash_out >= 0");

        migrationBuilder.CreateIndex(
            name: "ix_cash_movements_shift_id_client_reference",
            schema: "pos",
            table: "cash_movements",
            columns: new[] { "shift_id", "client_reference" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_cash_reasons_code",
            schema: "pos",
            table: "cash_reasons",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "cash_movements",
            schema: "pos");

        migrationBuilder.DropTable(
            name: "cash_reasons",
            schema: "pos");

        migrationBuilder.DropCheckConstraint(
            name: "ck_shifts_cash_moved",
            schema: "pos",
            table: "shifts");

        migrationBuilder.DropColumn(
            name: "cash_in",
            schema: "pos",
            table: "shifts");

        migrationBuilder.DropColumn(
            name: "cash_out",
            schema: "pos",
            table: "shifts");
    }
}
