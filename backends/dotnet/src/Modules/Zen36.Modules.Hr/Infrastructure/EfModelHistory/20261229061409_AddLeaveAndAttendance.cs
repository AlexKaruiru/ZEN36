using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Hr.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261229061409_AddLeaveAndAttendance : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "device_number",
            schema: "hr",
            table: "employees",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "may_work_remotely",
            schema: "hr",
            table: "employees",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "phone",
            schema: "hr",
            table: "employees",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "user_name",
            schema: "hr",
            table: "employees",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "attendance_notes",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                day = table.Column<DateOnly>(type: "date", nullable: false),
                mark = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_attendance_notes", x => x.id);
                table.ForeignKey(
                    name: "fk_attendance_notes_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clock_pins",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                failures = table.Column<int>(type: "integer", nullable: false),
                closed_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clock_pins", x => x.id);
                table.ForeignKey(
                    name: "fk_clock_pins_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "holidays",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                every_year = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_holidays", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "leave_types",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                days_per_year = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: true),
                is_paid = table.Column<bool>(type: "boolean", nullable: false),
                counts_all_days = table.Column<bool>(type: "boolean", nullable: false),
                carry_over_days = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_leave_types", x => x.id);
                table.CheckConstraint("ck_leave_types_days", "(days_per_year IS NULL OR days_per_year > 0) AND carry_over_days >= 0");
            });

        migrationBuilder.CreateTable(
            name: "work_days",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                day = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                from_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                to_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_work_days", x => x.id);
                table.CheckConstraint("ck_work_days_times", "(from_time IS NULL AND to_time IS NULL) OR from_time < to_time");
            });

        migrationBuilder.CreateTable(
            name: "work_places",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                latitude = table.Column<double>(type: "double precision", nullable: true),
                longitude = table.Column<double>(type: "double precision", nullable: true),
                radius_meters = table.Column<int>(type: "integer", nullable: false),
                scan_needs_location = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                scan_secret = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_work_places", x => x.id);
                table.CheckConstraint("ck_work_places_point", "(latitude IS NULL) = (longitude IS NULL) AND radius_meters > 0");
            });

        migrationBuilder.CreateTable(
            name: "leave_adjustments",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                type_id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                days = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                is_carry_over = table.Column<bool>(type: "boolean", nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_leave_adjustments", x => x.id);
                table.ForeignKey(
                    name: "fk_leave_adjustments_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_leave_adjustments_leave_type_type_id",
                    column: x => x.type_id,
                    principalSchema: "hr",
                    principalTable: "leave_types",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "leave_requests",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                employee_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                type_id = table.Column<Guid>(type: "uuid", nullable: false),
                type_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                from_date = table.Column<DateOnly>(type: "date", nullable: false),
                to_date = table.Column<DateOnly>(type: "date", nullable: false),
                portion = table.Column<decimal>(type: "numeric(3,2)", precision: 3, scale: 2, nullable: false),
                start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                days = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                cancel_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                deleted_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                maker = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verifier_remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_leave_requests", x => x.id);
                table.CheckConstraint("ck_leave_requests_days", "from_date <= to_date AND days > 0 AND (portion = 1 OR (portion IN (0.25, 0.5, 0.75) AND from_date = to_date))");
                table.ForeignKey(
                    name: "fk_leave_requests_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_leave_requests_leave_type_type_id",
                    column: x => x.type_id,
                    principalSchema: "hr",
                    principalTable: "leave_types",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clock_devices",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                place_id = table.Column<Guid>(type: "uuid", nullable: true),
                key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clock_devices", x => x.id);
                table.ForeignKey(
                    name: "fk_clock_devices_work_place_place_id",
                    column: x => x.place_id,
                    principalSchema: "hr",
                    principalTable: "work_places",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clock_events",
            schema: "hr",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                day = table.Column<DateOnly>(type: "date", nullable: false),
                clocked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                direction = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                place_id = table.Column<Guid>(type: "uuid", nullable: true),
                device_id = table.Column<Guid>(type: "uuid", nullable: true),
                external_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                latitude = table.Column<double>(type: "double precision", nullable: true),
                longitude = table.Column<double>(type: "double precision", nullable: true),
                accuracy_meters = table.Column<int>(type: "integer", nullable: true),
                distance_meters = table.Column<int>(type: "integer", nullable: true),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                voided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                voided_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                void_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clock_events", x => x.id);
                table.ForeignKey(
                    name: "fk_clock_events_clock_devices_device_id",
                    column: x => x.device_id,
                    principalSchema: "hr",
                    principalTable: "clock_devices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clock_events_employees_employee_id",
                    column: x => x.employee_id,
                    principalSchema: "hr",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_clock_events_work_place_place_id",
                    column: x => x.place_id,
                    principalSchema: "hr",
                    principalTable: "work_places",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_employees_device_number",
            schema: "hr",
            table: "employees",
            column: "device_number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_employees_phone",
            schema: "hr",
            table: "employees",
            column: "phone",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_employees_user_name",
            schema: "hr",
            table: "employees",
            column: "user_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_attendance_notes_day",
            schema: "hr",
            table: "attendance_notes",
            column: "day");

        migrationBuilder.CreateIndex(
            name: "ix_attendance_notes_employee_id_day",
            schema: "hr",
            table: "attendance_notes",
            columns: new[] { "employee_id", "day" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_clock_devices_code",
            schema: "hr",
            table: "clock_devices",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_clock_devices_place_id",
            schema: "hr",
            table: "clock_devices",
            column: "place_id");

        migrationBuilder.CreateIndex(
            name: "ix_clock_events_day",
            schema: "hr",
            table: "clock_events",
            column: "day");

        migrationBuilder.CreateIndex(
            name: "ix_clock_events_device_id_external_id",
            schema: "hr",
            table: "clock_events",
            columns: new[] { "device_id", "external_id" },
            unique: true,
            filter: "external_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_clock_events_employee_id_clocked_at",
            schema: "hr",
            table: "clock_events",
            columns: new[] { "employee_id", "clocked_at" });

        migrationBuilder.CreateIndex(
            name: "ix_clock_events_place_id",
            schema: "hr",
            table: "clock_events",
            column: "place_id");

        migrationBuilder.CreateIndex(
            name: "ix_clock_pins_employee_id",
            schema: "hr",
            table: "clock_pins",
            column: "employee_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_holidays_date",
            schema: "hr",
            table: "holidays",
            column: "date");

        migrationBuilder.CreateIndex(
            name: "ix_leave_adjustments_employee_id_type_id_year",
            schema: "hr",
            table: "leave_adjustments",
            columns: new[] { "employee_id", "type_id", "year" },
            unique: true,
            filter: "is_carry_over");

        migrationBuilder.CreateIndex(
            name: "ix_leave_adjustments_type_id",
            schema: "hr",
            table: "leave_adjustments",
            column: "type_id");

        migrationBuilder.CreateIndex(
            name: "ix_leave_adjustments_year",
            schema: "hr",
            table: "leave_adjustments",
            column: "year");

        migrationBuilder.CreateIndex(
            name: "ix_leave_requests_employee_id_from_date",
            schema: "hr",
            table: "leave_requests",
            columns: new[] { "employee_id", "from_date" });

        migrationBuilder.CreateIndex(
            name: "ix_leave_requests_from_date",
            schema: "hr",
            table: "leave_requests",
            column: "from_date");

        migrationBuilder.CreateIndex(
            name: "ix_leave_requests_number",
            schema: "hr",
            table: "leave_requests",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_leave_requests_type_id",
            schema: "hr",
            table: "leave_requests",
            column: "type_id");

        migrationBuilder.CreateIndex(
            name: "ix_leave_types_code",
            schema: "hr",
            table: "leave_types",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_work_days_day",
            schema: "hr",
            table: "work_days",
            column: "day",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_work_places_code",
            schema: "hr",
            table: "work_places",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "attendance_notes",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "clock_events",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "clock_pins",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "holidays",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "leave_adjustments",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "leave_requests",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "work_days",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "clock_devices",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "leave_types",
            schema: "hr");

        migrationBuilder.DropTable(
            name: "work_places",
            schema: "hr");

        migrationBuilder.DropIndex(
            name: "ix_employees_device_number",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropIndex(
            name: "ix_employees_phone",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropIndex(
            name: "ix_employees_user_name",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "device_number",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "may_work_remotely",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "phone",
            schema: "hr",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "user_name",
            schema: "hr",
            table: "employees");
    }
}
