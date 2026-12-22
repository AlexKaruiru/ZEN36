using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Education.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221172112_AddTimetables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "department",
            schema: "edu",
            table: "subjects",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "timetables",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                days_per_week = table.Column<int>(type: "integer", nullable: false),
                periods_per_day = table.Column<int>(type: "integer", nullable: false),
                max_subject_per_day = table.Column<int>(type: "integer", nullable: false),
                teacher_max_per_day = table.Column<int>(type: "integer", nullable: false),
                published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_timetables", x => x.id);
                table.CheckConstraint("ck_timetables_shape", "days_per_week BETWEEN 1 AND 6 AND periods_per_day BETWEEN 1 AND 14");
                table.ForeignKey(
                    name: "fk_timetables_terms_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "lesson_covers",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timetable_id = table.Column<Guid>(type: "uuid", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                period = table.Column<int>(type: "integer", nullable: false),
                stream_id = table.Column<Guid>(type: "uuid", nullable: false),
                subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                absent_staff_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                cover_staff_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                cover_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_lesson_covers", x => x.id);
                table.ForeignKey(
                    name: "fk_lesson_covers_streams_stream_id",
                    column: x => x.stream_id,
                    principalSchema: "edu",
                    principalTable: "streams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_lesson_covers_subject_subject_id",
                    column: x => x.subject_id,
                    principalSchema: "edu",
                    principalTable: "subjects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_lesson_covers_timetable_timetable_id",
                    column: x => x.timetable_id,
                    principalSchema: "edu",
                    principalTable: "timetables",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "teacher_unavailability",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timetable_id = table.Column<Guid>(type: "uuid", nullable: false),
                staff_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                day = table.Column<int>(type: "integer", nullable: false),
                period = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_teacher_unavailability", x => x.id);
                table.ForeignKey(
                    name: "fk_teacher_unavailability_timetable_timetable_id",
                    column: x => x.timetable_id,
                    principalSchema: "edu",
                    principalTable: "timetables",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "timetable_lessons",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timetable_id = table.Column<Guid>(type: "uuid", nullable: false),
                day = table.Column<int>(type: "integer", nullable: false),
                period = table.Column<int>(type: "integer", nullable: false),
                stream_id = table.Column<Guid>(type: "uuid", nullable: false),
                subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                staff_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                teacher_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_timetable_lessons", x => x.id);
                table.CheckConstraint("ck_timetable_lessons_slot", "day BETWEEN 1 AND 6 AND period BETWEEN 1 AND 14");
                table.ForeignKey(
                    name: "fk_timetable_lessons_streams_stream_id",
                    column: x => x.stream_id,
                    principalSchema: "edu",
                    principalTable: "streams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_timetable_lessons_subjects_subject_id",
                    column: x => x.subject_id,
                    principalSchema: "edu",
                    principalTable: "subjects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_timetable_lessons_timetables_timetable_id",
                    column: x => x.timetable_id,
                    principalSchema: "edu",
                    principalTable: "timetables",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "timetable_requirements",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                timetable_id = table.Column<Guid>(type: "uuid", nullable: false),
                stream_id = table.Column<Guid>(type: "uuid", nullable: false),
                subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                lessons_per_week = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_timetable_requirements", x => x.id);
                table.CheckConstraint("ck_timetable_requirements_lessons", "lessons_per_week BETWEEN 1 AND 40");
                table.ForeignKey(
                    name: "fk_timetable_requirements_streams_stream_id",
                    column: x => x.stream_id,
                    principalSchema: "edu",
                    principalTable: "streams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_timetable_requirements_subjects_subject_id",
                    column: x => x.subject_id,
                    principalSchema: "edu",
                    principalTable: "subjects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_timetable_requirements_timetables_timetable_id",
                    column: x => x.timetable_id,
                    principalSchema: "edu",
                    principalTable: "timetables",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_lesson_covers_stream_id",
            schema: "edu",
            table: "lesson_covers",
            column: "stream_id");

        migrationBuilder.CreateIndex(
            name: "ix_lesson_covers_subject_id",
            schema: "edu",
            table: "lesson_covers",
            column: "subject_id");

        migrationBuilder.CreateIndex(
            name: "ix_lesson_covers_timetable_id_date_period_cover_staff_no",
            schema: "edu",
            table: "lesson_covers",
            columns: new[] { "timetable_id", "date", "period", "cover_staff_no" },
            unique: true,
            filter: "cover_staff_no IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_lesson_covers_timetable_id_date_period_stream_id",
            schema: "edu",
            table: "lesson_covers",
            columns: new[] { "timetable_id", "date", "period", "stream_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_teacher_unavailability_timetable_id_staff_no_day_period",
            schema: "edu",
            table: "teacher_unavailability",
            columns: new[] { "timetable_id", "staff_no", "day", "period" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "ix_timetable_lessons_stream_id",
            schema: "edu",
            table: "timetable_lessons",
            column: "stream_id");

        migrationBuilder.CreateIndex(
            name: "ix_timetable_lessons_subject_id",
            schema: "edu",
            table: "timetable_lessons",
            column: "subject_id");

        migrationBuilder.CreateIndex(
            name: "ix_timetable_lessons_timetable_id_day_period_staff_no",
            schema: "edu",
            table: "timetable_lessons",
            columns: new[] { "timetable_id", "day", "period", "staff_no" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_timetable_lessons_timetable_id_day_period_stream_id",
            schema: "edu",
            table: "timetable_lessons",
            columns: new[] { "timetable_id", "day", "period", "stream_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_timetable_requirements_stream_id",
            schema: "edu",
            table: "timetable_requirements",
            column: "stream_id");

        migrationBuilder.CreateIndex(
            name: "ix_timetable_requirements_subject_id",
            schema: "edu",
            table: "timetable_requirements",
            column: "subject_id");

        migrationBuilder.CreateIndex(
            name: "ix_timetable_requirements_timetable_id_stream_id_subject_id",
            schema: "edu",
            table: "timetable_requirements",
            columns: new[] { "timetable_id", "stream_id", "subject_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_timetables_code",
            schema: "edu",
            table: "timetables",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_timetables_term_id",
            schema: "edu",
            table: "timetables",
            column: "term_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "lesson_covers",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "teacher_unavailability",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "timetable_lessons",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "timetable_requirements",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "timetables",
            schema: "edu");

        migrationBuilder.DropColumn(
            name: "department",
            schema: "edu",
            table: "subjects");
    }
}
