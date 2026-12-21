using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Education.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261221120656_InitialEducation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "edu");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "edu",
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
            name: "grades",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                level = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_grades", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "grading_scales",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_grading_scales", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "students",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                admission_no = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                first_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                last_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                other_names = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                gender = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: true),
                date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                guardian_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                guardian_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                guardian_email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                admitted_on = table.Column<DateOnly>(type: "date", nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                left_on = table.Column<DateOnly>(type: "date", nullable: true),
                customer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_students", x => x.id);
                table.CheckConstraint("ck_students_left", "(status = 'Active') = (left_on IS NULL)");
            });

        migrationBuilder.CreateTable(
            name: "subjects",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_subjects", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "terms",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_terms", x => x.id);
                table.CheckConstraint("ck_terms_valid", "number BETWEEN 1 AND 4 AND end_date >= start_date");
            });

        migrationBuilder.CreateTable(
            name: "streams",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                grade_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                campus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_streams", x => x.id);
                table.ForeignKey(
                    name: "fk_streams_grade_grade_id",
                    column: x => x.grade_id,
                    principalSchema: "edu",
                    principalTable: "grades",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "grade_bands",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                scale_id = table.Column<Guid>(type: "uuid", nullable: false),
                min = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                grade = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                points = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                remark = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_grade_bands", x => x.id);
                table.CheckConstraint("ck_grade_bands_range", "min BETWEEN 0 AND 100 AND points >= 0");
                table.ForeignKey(
                    name: "fk_grade_bands_grading_scales_scale_id",
                    column: x => x.scale_id,
                    principalSchema: "edu",
                    principalTable: "grading_scales",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "combinations",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: true),
                scale_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_combinations", x => x.id);
                table.ForeignKey(
                    name: "fk_combinations_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "exams",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                sat_on = table.Column<DateOnly>(type: "date", nullable: false),
                out_of = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                scale_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                published_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_exams", x => x.id);
                table.CheckConstraint("ck_exams_out_of", "out_of > 0 AND out_of <= 1000");
                table.ForeignKey(
                    name: "fk_exams_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "fee_billings",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_fee_billings", x => x.id);
                table.ForeignKey(
                    name: "fk_fee_billings_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_fee_billings_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "fee_structures",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                term_id = table.Column<Guid>(type: "uuid", nullable: false),
                grade_id = table.Column<Guid>(type: "uuid", nullable: false),
                billed = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_fee_structures", x => x.id);
                table.ForeignKey(
                    name: "fk_fee_structures_grade_grade_id",
                    column: x => x.grade_id,
                    principalSchema: "edu",
                    principalTable: "grades",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_fee_structures_term_term_id",
                    column: x => x.term_id,
                    principalSchema: "edu",
                    principalTable: "terms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "enrolments",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                stream_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_enrolments", x => x.id);
                table.ForeignKey(
                    name: "fk_enrolments_streams_stream_id",
                    column: x => x.stream_id,
                    principalSchema: "edu",
                    principalTable: "streams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_enrolments_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "teaching_assignments",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                stream_id = table.Column<Guid>(type: "uuid", nullable: false),
                subject_id = table.Column<Guid>(type: "uuid", nullable: true),
                staff_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                teacher_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_teaching_assignments", x => x.id);
                table.ForeignKey(
                    name: "fk_teaching_assignments_streams_stream_id",
                    column: x => x.stream_id,
                    principalSchema: "edu",
                    principalTable: "streams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_teaching_assignments_subjects_subject_id",
                    column: x => x.subject_id,
                    principalSchema: "edu",
                    principalTable: "subjects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "combination_parts",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                combination_id = table.Column<Guid>(type: "uuid", nullable: false),
                exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                weight = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_combination_parts", x => x.id);
                table.CheckConstraint("ck_combination_parts_weight", "weight > 0 AND weight <= 100");
                table.ForeignKey(
                    name: "fk_combination_parts_combinations_combination_id",
                    column: x => x.combination_id,
                    principalSchema: "edu",
                    principalTable: "combinations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_combination_parts_exam_exam_id",
                    column: x => x.exam_id,
                    principalSchema: "edu",
                    principalTable: "exams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "marks",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                exam_id = table.Column<Guid>(type: "uuid", nullable: false),
                student_id = table.Column<Guid>(type: "uuid", nullable: false),
                subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                score = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_marks", x => x.id);
                table.CheckConstraint("ck_marks_score", "score >= 0");
                table.ForeignKey(
                    name: "fk_marks_exams_exam_id",
                    column: x => x.exam_id,
                    principalSchema: "edu",
                    principalTable: "exams",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_marks_student_student_id",
                    column: x => x.student_id,
                    principalSchema: "edu",
                    principalTable: "students",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_marks_subject_subject_id",
                    column: x => x.subject_id,
                    principalSchema: "edu",
                    principalTable: "subjects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "fee_lines",
            schema: "edu",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                structure_id = table.Column<Guid>(type: "uuid", nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                income_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_fee_lines", x => x.id);
                table.CheckConstraint("ck_fee_lines_amount", "amount > 0");
                table.ForeignKey(
                    name: "fk_fee_lines_fee_structures_structure_id",
                    column: x => x.structure_id,
                    principalSchema: "edu",
                    principalTable: "fee_structures",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "edu",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "edu",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_combination_parts_combination_id_exam_id",
            schema: "edu",
            table: "combination_parts",
            columns: new[] { "combination_id", "exam_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_combination_parts_exam_id",
            schema: "edu",
            table: "combination_parts",
            column: "exam_id");

        migrationBuilder.CreateIndex(
            name: "ix_combinations_code",
            schema: "edu",
            table: "combinations",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_combinations_term_id",
            schema: "edu",
            table: "combinations",
            column: "term_id");

        migrationBuilder.CreateIndex(
            name: "ix_enrolments_stream_id",
            schema: "edu",
            table: "enrolments",
            column: "stream_id");

        migrationBuilder.CreateIndex(
            name: "ix_enrolments_student_id_year",
            schema: "edu",
            table: "enrolments",
            columns: new[] { "student_id", "year" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_enrolments_year_stream_id",
            schema: "edu",
            table: "enrolments",
            columns: new[] { "year", "stream_id" });

        migrationBuilder.CreateIndex(
            name: "ix_exams_code",
            schema: "edu",
            table: "exams",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_exams_term_id",
            schema: "edu",
            table: "exams",
            column: "term_id");

        migrationBuilder.CreateIndex(
            name: "ix_exams_year",
            schema: "edu",
            table: "exams",
            column: "year");

        migrationBuilder.CreateIndex(
            name: "ix_fee_billings_student_id",
            schema: "edu",
            table: "fee_billings",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_fee_billings_term_id_student_id",
            schema: "edu",
            table: "fee_billings",
            columns: new[] { "term_id", "student_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_fee_lines_structure_id",
            schema: "edu",
            table: "fee_lines",
            column: "structure_id");

        migrationBuilder.CreateIndex(
            name: "ix_fee_structures_grade_id",
            schema: "edu",
            table: "fee_structures",
            column: "grade_id");

        migrationBuilder.CreateIndex(
            name: "ix_fee_structures_term_id_grade_id",
            schema: "edu",
            table: "fee_structures",
            columns: new[] { "term_id", "grade_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_grade_bands_scale_id_min",
            schema: "edu",
            table: "grade_bands",
            columns: new[] { "scale_id", "min" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_grades_code",
            schema: "edu",
            table: "grades",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_grading_scales_code",
            schema: "edu",
            table: "grading_scales",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_marks_exam_id_student_id_subject_id",
            schema: "edu",
            table: "marks",
            columns: new[] { "exam_id", "student_id", "subject_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_marks_student_id",
            schema: "edu",
            table: "marks",
            column: "student_id");

        migrationBuilder.CreateIndex(
            name: "ix_marks_subject_id",
            schema: "edu",
            table: "marks",
            column: "subject_id");

        migrationBuilder.CreateIndex(
            name: "ix_streams_code",
            schema: "edu",
            table: "streams",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_streams_grade_id_name",
            schema: "edu",
            table: "streams",
            columns: new[] { "grade_id", "name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_students_admission_no",
            schema: "edu",
            table: "students",
            column: "admission_no",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_students_customer_code",
            schema: "edu",
            table: "students",
            column: "customer_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_subjects_code",
            schema: "edu",
            table: "subjects",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_teaching_assignments_stream_id",
            schema: "edu",
            table: "teaching_assignments",
            column: "stream_id");

        migrationBuilder.CreateIndex(
            name: "ix_teaching_assignments_subject_id",
            schema: "edu",
            table: "teaching_assignments",
            column: "subject_id");

        migrationBuilder.CreateIndex(
            name: "ix_teaching_assignments_year_stream_id_subject_id",
            schema: "edu",
            table: "teaching_assignments",
            columns: new[] { "year", "stream_id", "subject_id" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "ix_terms_code",
            schema: "edu",
            table: "terms",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_terms_year_number",
            schema: "edu",
            table: "terms",
            columns: new[] { "year", "number" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "combination_parts",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "enrolments",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "fee_billings",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "fee_lines",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "grade_bands",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "marks",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "teaching_assignments",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "combinations",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "fee_structures",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "grading_scales",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "exams",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "students",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "streams",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "subjects",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "terms",
            schema: "edu");

        migrationBuilder.DropTable(
            name: "grades",
            schema: "edu");
    }
}
