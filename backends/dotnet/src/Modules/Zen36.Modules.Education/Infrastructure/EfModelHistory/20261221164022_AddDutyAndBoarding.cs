using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Education.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221164022_AddDutyAndBoarding : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "boarders_only",
            schema: "edu",
            table: "fee_lines",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "dormitories",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                gender = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: true),
                capacity = table.Column<int>(type: "integer", nullable: false),
                campus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_dormitories", x => x.id);
                table.CheckConstraint("ck_dormitories_capacity", "capacity BETWEEN 1 AND 2000");
            });

        migrationBuilder.CreateTable(
            name: "duty_rosters",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: false),
                teachers_per_slot = table.Column<int>(type: "integer", nullable: false),
                slot_length = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_duty_rosters", x => x.id);
                table.CheckConstraint("ck_duty_rosters_valid", "teachers_per_slot BETWEEN 1 AND 20 AND end_date >= start_date");
                table.ForeignKey(
                    name: "fk_duty_rosters_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "exeats",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                left_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expected_back = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                collected_by = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                returned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_exeats", x => x.id);
                table.CheckConstraint("ck_exeats_times", "expected_back > left_at AND (returned_at IS NULL OR returned_at >= left_at)");
                table.ForeignKey(
                    name: "fk_exeats_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "boarding_allocations",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                dormitory_id = table.Column<Guid>(type: "uuid", nullable: false),
                bed_no = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_boarding_allocations", x => x.id);
                table.ForeignKey(
                    name: "fk_boarding_allocations_dormitory_dormitory_id",
                    column: x => x.dormitory_id,
                    principalSchema: "edu",
                    principalTable: "dormitories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_boarding_allocations_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_boarding_allocations_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "duty_assignments",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                roster_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_date = table.Column<DateOnly>(type: "date", nullable: false),
                to_date = table.Column<DateOnly>(type: "date", nullable: false),
                staff_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                teacher_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_duty_assignments", x => x.id);
                table.CheckConstraint("ck_duty_assignments_dates", "to_date >= from_date");
                table.ForeignKey(
                    name: "fk_duty_assignments_duty_roster_roster_id",
                    column: x => x.roster_id,
                    principalSchema: "edu",
                    principalTable: "duty_rosters",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_boarding_allocations_dormitory_id",
            schema: "edu",
            table: "boarding_allocations",
            column: "dormitory_id");

        migrationBuilder.CreateIndex(
            name: "ix_boarding_allocations_student_id_term_id",
            schema: "edu",
            table: "boarding_allocations",
            columns: new[] { "student_id", "term_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_boarding_allocations_term_id_dormitory_id_bed_no",
            schema: "edu",
            table: "boarding_allocations",
            columns: new[] { "term_id", "dormitory_id", "bed_no" },
            unique: true,
            filter: "bed_no IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_dormitories_code",
            schema: "edu",
            table: "dormitories",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_duty_assignments_from_date_to_date",
            schema: "edu",
            table: "duty_assignments",
            columns: new[] { "from_date", "to_date" });

        migrationBuilder.CreateIndex(
            name: "ix_duty_assignments_roster_id_from_date_staff_no",
            schema: "edu",
            table: "duty_assignments",
            columns: new[] { "roster_id", "from_date", "staff_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_duty_rosters_code",
            schema: "edu",
            table: "duty_rosters",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_duty_rosters_term_id",
            schema: "edu",
            table: "duty_rosters",
            column: "term_id");

        migrationBuilder.CreateIndex(
            name: "ux_exeats_one_open",
            schema: "edu",
            table: "exeats",
            column: "student_id",
            unique: true,
            filter: "returned_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "boarding_allocations",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "duty_assignments",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "exeats",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "dormitories",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "duty_rosters",
            schema: "edu");

        migrationBuilder.DropColumn(
            name: "boarders_only",
            schema: "edu",
            table: "fee_lines");
    }
}
