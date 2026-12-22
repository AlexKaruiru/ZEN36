using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zen36.Modules.Healthcare.Infrastructure.EfModelHistory;

/// <inheritdoc />
public partial class _20261222073649_InitialHealthcare : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "hms");

        migrationBuilder.CreateTable(
            name: "audit_log",
            schema: "hms",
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
            name: "patients",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                patient_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                gender = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                national_id = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                next_of_kin_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                next_of_kin_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                customer_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                died_on = table.Column<DateOnly>(type: "date", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_patients", x => x.id);
                table.CheckConstraint("ck_patients_gender", "gender IN ('M', 'F')");
            });

        migrationBuilder.CreateTable(
            name: "payers",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                co_pay_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                requires_pre_auth = table.Column<bool>(type: "boolean", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payers", x => x.id);
                table.UniqueConstraint("ak_payer_code", x => x.code);
                table.CheckConstraint("ck_payers_co_pay", "co_pay_percent BETWEEN 0 AND 100");
            });

        migrationBuilder.CreateTable(
            name: "services",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                department = table.Column<int>(type: "integer", nullable: false),
                income_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                price = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                item_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_services", x => x.id);
                table.UniqueConstraint("ak_services_code", x => x.code);
                table.CheckConstraint("ck_services_price", "price >= 0");
            });

        migrationBuilder.CreateTable(
            name: "appointments",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                clinician = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                minutes = table.Column<int>(type: "integer", nullable: false),
                reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                branch = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                visit_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_appointments", x => x.id);
                table.CheckConstraint("ck_appointments_minutes", "minutes BETWEEN 5 AND 480");
                table.ForeignKey(
                    name: "fk_appointments_patient_patient_id",
                    column: x => x.patient_id,
                    principalSchema: "hms",
                    principalTable: "patients",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "patient_covers",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                payer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                member_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                valid_to = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_patient_covers", x => x.id);
                table.ForeignKey(
                    name: "fk_patient_covers_patients_patient_id",
                    column: x => x.patient_id,
                    principalSchema: "hms",
                    principalTable: "patients",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_patient_covers_payer_payer_code",
                    column: x => x.payer_code,
                    principalSchema: "hms",
                    principalTable: "payers",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "payer_prices",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_id = table.Column<Guid>(type: "uuid", nullable: false),
                payer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                price = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: true),
                excluded = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payer_prices", x => x.id);
                table.CheckConstraint("ck_payer_prices_one", "(price IS NULL) = excluded AND (price IS NULL OR price >= 0)");
                table.ForeignKey(
                    name: "fk_payer_prices_payers_payer_code",
                    column: x => x.payer_code,
                    principalSchema: "hms",
                    principalTable: "payers",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_payer_prices_services_service_id",
                    column: x => x.service_id,
                    principalSchema: "hms",
                    principalTable: "services",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "wards",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                gender = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: true),
                bed_count = table.Column<int>(type: "integer", nullable: false),
                bed_service_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                branch = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_wards", x => x.id);
                table.CheckConstraint("ck_wards_beds", "bed_count BETWEEN 1 AND 500");
                table.ForeignKey(
                    name: "fk_wards_services_bed_service_code",
                    column: x => x.bed_service_code,
                    principalSchema: "hms",
                    principalTable: "services",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "visits",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visit_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<int>(type: "integer", nullable: false),
                stage = table.Column<int>(type: "integer", nullable: false),
                payer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                member_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                pre_auth_no = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                branch = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ward_id = table.Column<Guid>(type: "uuid", nullable: true),
                bed_no = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                admitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                discharged_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_visits", x => x.id);
                table.ForeignKey(
                    name: "fk_visits_patients_patient_id",
                    column: x => x.patient_id,
                    principalSchema: "hms",
                    principalTable: "patients",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_visits_payers_payer_code",
                    column: x => x.payer_code,
                    principalSchema: "hms",
                    principalTable: "payers",
                    principalColumn: "code",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_visits_ward_ward_id",
                    column: x => x.ward_id,
                    principalSchema: "hms",
                    principalTable: "wards",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "clinical_notes",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                written_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                written_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_clinical_notes", x => x.id);
                table.ForeignKey(
                    name: "fk_clinical_notes_visit_visit_id",
                    column: x => x.visit_id,
                    principalSchema: "hms",
                    principalTable: "visits",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "diagnoses",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                icd10code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                is_primary = table.Column<bool>(type: "boolean", nullable: false),
                diagnosed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_diagnoses", x => x.id);
                table.ForeignKey(
                    name: "fk_diagnoses_visit_visit_id",
                    column: x => x.visit_id,
                    principalSchema: "hms",
                    principalTable: "visits",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "orders",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_id = table.Column<Guid>(type: "uuid", nullable: false),
                department = table.Column<int>(type: "integer", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                instructions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                ordered_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                ordered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                result = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                abnormal = table.Column<bool>(type: "boolean", nullable: true),
                result_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                result_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                verified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                stock_document = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_orders", x => x.id);
                table.CheckConstraint("ck_orders_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "fk_orders_medical_service_service_id",
                    column: x => x.service_id,
                    principalSchema: "hms",
                    principalTable: "services",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_orders_visit_visit_id",
                    column: x => x.visit_id,
                    principalSchema: "hms",
                    principalTable: "visits",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "visit_invoices",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                party = table.Column<int>(type: "integer", nullable: false),
                payer_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                invoice_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                billed_on = table.Column<DateOnly>(type: "date", nullable: false),
                claim_status = table.Column<int>(type: "integer", nullable: false),
                claim_batch = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                submitted_on = table.Column<DateOnly>(type: "date", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_visit_invoices", x => x.id);
                table.ForeignKey(
                    name: "fk_visit_invoices_visits_visit_id",
                    column: x => x.visit_id,
                    principalSchema: "hms",
                    principalTable: "visits",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "vitals",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                taken_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                temperature_c = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                pulse = table.Column<int>(type: "integer", nullable: true),
                systolic = table.Column<int>(type: "integer", nullable: true),
                diastolic = table.Column<int>(type: "integer", nullable: true),
                respiratory_rate = table.Column<int>(type: "integer", nullable: true),
                sp_o2 = table.Column<int>(type: "integer", nullable: true),
                weight_kg = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                height_cm = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                taken_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vitals", x => x.id);
                table.ForeignKey(
                    name: "fk_vitals_visits_visit_id",
                    column: x => x.visit_id,
                    principalSchema: "hms",
                    principalTable: "visits",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "charges",
            schema: "hms",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                visit_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_id = table.Column<Guid>(type: "uuid", nullable: false),
                order_id = table.Column<Guid>(type: "uuid", nullable: true),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                income_account_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                department = table.Column<int>(type: "integer", nullable: false),
                quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                payer_share = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                charged_on = table.Column<DateOnly>(type: "date", nullable: false),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_charges", x => x.id);
                table.CheckConstraint("ck_charges_amounts", "quantity > 0 AND unit_price >= 0 AND payer_share >= 0");
                table.ForeignKey(
                    name: "fk_charges_clinical_order_order_id",
                    column: x => x.order_id,
                    principalSchema: "hms",
                    principalTable: "orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_charges_medical_service_service_id",
                    column: x => x.service_id,
                    principalSchema: "hms",
                    principalTable: "services",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_charges_visit_visit_id",
                    column: x => x.visit_id,
                    principalSchema: "hms",
                    principalTable: "visits",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_appointments_clinician_starts_at",
            schema: "hms",
            table: "appointments",
            columns: new[] { "clinician", "starts_at" });

        migrationBuilder.CreateIndex(
            name: "ix_appointments_patient_id",
            schema: "hms",
            table: "appointments",
            column: "patient_id");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_changed_at",
            schema: "hms",
            table: "audit_log",
            column: "changed_at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_log_entity_type_entity_id",
            schema: "hms",
            table: "audit_log",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_charges_charged_on",
            schema: "hms",
            table: "charges",
            column: "charged_on");

        migrationBuilder.CreateIndex(
            name: "ix_charges_order_id",
            schema: "hms",
            table: "charges",
            column: "order_id");

        migrationBuilder.CreateIndex(
            name: "ix_charges_service_id",
            schema: "hms",
            table: "charges",
            column: "service_id");

        migrationBuilder.CreateIndex(
            name: "ix_charges_visit_id",
            schema: "hms",
            table: "charges",
            column: "visit_id");

        migrationBuilder.CreateIndex(
            name: "ix_clinical_notes_visit_id",
            schema: "hms",
            table: "clinical_notes",
            column: "visit_id");

        migrationBuilder.CreateIndex(
            name: "ix_diagnoses_icd10code",
            schema: "hms",
            table: "diagnoses",
            column: "icd10code");

        migrationBuilder.CreateIndex(
            name: "ix_diagnoses_visit_id_icd10code",
            schema: "hms",
            table: "diagnoses",
            columns: new[] { "visit_id", "icd10code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_orders_department_status",
            schema: "hms",
            table: "orders",
            columns: new[] { "department", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_orders_service_id",
            schema: "hms",
            table: "orders",
            column: "service_id");

        migrationBuilder.CreateIndex(
            name: "ix_orders_visit_id",
            schema: "hms",
            table: "orders",
            column: "visit_id");

        migrationBuilder.CreateIndex(
            name: "ix_patient_covers_patient_id_payer_code",
            schema: "hms",
            table: "patient_covers",
            columns: new[] { "patient_id", "payer_code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_patient_covers_payer_code",
            schema: "hms",
            table: "patient_covers",
            column: "payer_code");

        migrationBuilder.CreateIndex(
            name: "ix_patients_customer_code",
            schema: "hms",
            table: "patients",
            column: "customer_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_patients_national_id",
            schema: "hms",
            table: "patients",
            column: "national_id");

        migrationBuilder.CreateIndex(
            name: "ix_patients_patient_no",
            schema: "hms",
            table: "patients",
            column: "patient_no",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payer_prices_payer_code",
            schema: "hms",
            table: "payer_prices",
            column: "payer_code");

        migrationBuilder.CreateIndex(
            name: "ix_payer_prices_service_id_payer_code",
            schema: "hms",
            table: "payer_prices",
            columns: new[] { "service_id", "payer_code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_payers_code",
            schema: "hms",
            table: "payers",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_services_code",
            schema: "hms",
            table: "services",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_visit_invoices_payer_code_claim_status_billed_on",
            schema: "hms",
            table: "visit_invoices",
            columns: new[] { "payer_code", "claim_status", "billed_on" });

        migrationBuilder.CreateIndex(
            name: "ix_visit_invoices_visit_id_party",
            schema: "hms",
            table: "visit_invoices",
            columns: new[] { "visit_id", "party" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_visits_payer_code",
            schema: "hms",
            table: "visits",
            column: "payer_code");

        migrationBuilder.CreateIndex(
            name: "ix_visits_visit_no",
            schema: "hms",
            table: "visits",
            column: "visit_no",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_visits_bed_taken",
            schema: "hms",
            table: "visits",
            columns: new[] { "ward_id", "bed_no" },
            unique: true,
            filter: "admitted_at IS NOT NULL AND discharged_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_visits_one_open",
            schema: "hms",
            table: "visits",
            column: "patient_id",
            unique: true,
            filter: "closed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_vitals_visit_id",
            schema: "hms",
            table: "vitals",
            column: "visit_id");

        migrationBuilder.CreateIndex(
            name: "ix_wards_bed_service_code",
            schema: "hms",
            table: "wards",
            column: "bed_service_code");

        migrationBuilder.CreateIndex(
            name: "ix_wards_code",
            schema: "hms",
            table: "wards",
            column: "code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "appointments",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "audit_log",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "charges",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "clinical_notes",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "diagnoses",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "patient_covers",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "payer_prices",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "visit_invoices",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "vitals",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "orders",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "visits",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "patients",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "payers",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "wards",
            schema: "hms");

        migrationBuilder.DropTable(
            name: "services",
            schema: "hms");
    }
}
