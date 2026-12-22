using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Education.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261222065336_AddFeeOptionsBursariesAttendance : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_fee_billings_term_id_student_id",
            schema: "edu",
            table: "fee_billings");

        migrationBuilder.AddColumn<bool>(
            name: "optional",
            schema: "edu",
            table: "fee_lines",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<decimal>(
            name: "discount",
            schema: "edu",
            table: "fee_billings",
            type: "numeric(19,2)",
            precision: 19,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "fixed_discount",
            schema: "edu",
            table: "fee_billings",
            type: "numeric(19,2)",
            precision: 19,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<int>(
            name: "sequence",
            schema: "edu",
            table: "fee_billings",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.CreateTable(
            name: "attendance_marks",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                stream_id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                taken_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_attendance_marks", x => x.id);
                table.CheckConstraint("ck_attendance_marks_status", "status BETWEEN 1 AND 4");
                table.ForeignKey(
                    name: "fk_attendance_marks_class_stream_stream_id",
                    column: x => x.stream_id,
                    principalSchema: "edu",
                    principalTable: "streams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_attendance_marks_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "bursaries",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bursaries", x => x.id);
                table.CheckConstraint("ck_bursaries_one_kind", "(percent IS NULL) <> (amount IS NULL) AND (percent IS NULL OR (percent > 0 AND percent <= 100)) AND (amount IS NULL OR amount > 0)");
                table.ForeignKey(
                    name: "fk_bursaries_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_bursaries_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "fee_billing_items",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                billing_id = table.Column<Guid>(type: "uuid", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                charged = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_fee_billing_items", x => x.id);
                table.CheckConstraint("ck_fee_billing_items_charged", "charged >= 0");
                table.ForeignKey(
                    name: "fk_fee_billing_items_fee_billings_billing_id",
                    column: x => x.billing_id,
                    principalSchema: "edu",
                    principalTable: "fee_billings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "fee_opt_ins",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                item = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_fee_opt_ins", x => x.id);
                table.ForeignKey(
                    name: "fk_fee_opt_ins_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_fee_opt_ins_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_fee_billings_term_id_student_id_sequence",
            schema: "edu",
            table: "fee_billings",
            columns: new[] { "term_id", "student_id", "sequence" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_fee_billings_sequence",
            schema: "edu",
            table: "fee_billings",
            sql: "sequence >= 1");

        migrationBuilder.CreateIndex(
            name: "ix_attendance_marks_date_student_id",
            schema: "edu",
            table: "attendance_marks",
            columns: new[] { "date", "student_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_attendance_marks_stream_id_date",
            schema: "edu",
            table: "attendance_marks",
            columns: new[] { "stream_id", "date" });

        migrationBuilder.CreateIndex(
            name: "ix_attendance_marks_student_id",
            schema: "edu",
            table: "attendance_marks",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_bursaries_student_id",
            schema: "edu",
            table: "bursaries",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_bursaries_term_id_student_id_name",
            schema: "edu",
            table: "bursaries",
            columns: new[] { "term_id", "student_id", "name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_fee_billing_items_billing_id",
            schema: "edu",
            table: "fee_billing_items",
            column: "billing_id");

        migrationBuilder.CreateIndex(
            name: "ix_fee_opt_ins_student_id",
            schema: "edu",
            table: "fee_opt_ins",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_fee_opt_ins_term_id_student_id_item",
            schema: "edu",
            table: "fee_opt_ins",
            columns: new[] { "term_id", "student_id", "item" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "attendance_marks",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "bursaries",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "fee_billing_items",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "fee_opt_ins",
            schema: "edu");

        migrationBuilder.DropIndex(
            name: "ix_fee_billings_term_id_student_id_sequence",
            schema: "edu",
            table: "fee_billings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_fee_billings_sequence",
            schema: "edu",
            table: "fee_billings");

        migrationBuilder.DropColumn(
            name: "optional",
            schema: "edu",
            table: "fee_lines");

        migrationBuilder.DropColumn(
            name: "discount",
            schema: "edu",
            table: "fee_billings");

        migrationBuilder.DropColumn(
            name: "fixed_discount",
            schema: "edu",
            table: "fee_billings");

        migrationBuilder.DropColumn(
            name: "sequence",
            schema: "edu",
            table: "fee_billings");

        migrationBuilder.CreateIndex(
            name: "ix_fee_billings_term_id_student_id",
            schema: "edu",
            table: "fee_billings",
            columns: new[] { "term_id", "student_id" },
            unique: true);
    }
}
