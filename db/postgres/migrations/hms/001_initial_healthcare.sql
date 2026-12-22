-- InitialHealthcare (hms). Generated from the EF model on 2026-12-22; reviewed by: Claude (new schema; payer and service codes are alternate keys other rows point at)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'hms') THEN
        CREATE SCHEMA hms;
    END IF;
END $EF$;

CREATE TABLE hms.audit_log (
    id uuid NOT NULL,
    entity_type character varying(100) NOT NULL,
    entity_id uuid NOT NULL,
    action character varying(20) NOT NULL,
    changed_by character varying(100) NOT NULL,
    changed_at timestamp with time zone NOT NULL,
    old_values jsonb,
    new_values jsonb,
    trace_id character varying(64),
    CONSTRAINT pk_audit_log PRIMARY KEY (id)
);

CREATE TABLE hms.patients (
    id uuid NOT NULL,
    patient_no character varying(20) NOT NULL,
    first_name character varying(100) NOT NULL,
    last_name character varying(100) NOT NULL,
    gender character varying(1) NOT NULL,
    date_of_birth date,
    national_id character varying(30),
    phone character varying(30),
    next_of_kin_name character varying(200),
    next_of_kin_phone character varying(30),
    customer_code character varying(30) NOT NULL,
    status integer NOT NULL,
    died_on date,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_patients PRIMARY KEY (id),
    CONSTRAINT ck_patients_gender CHECK (gender IN ('M', 'F'))
);

CREATE TABLE hms.payers (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    kind integer NOT NULL,
    co_pay_percent numeric(5,2) NOT NULL,
    requires_pre_auth boolean NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_payers PRIMARY KEY (id),
    CONSTRAINT ak_payer_code UNIQUE (code),
    CONSTRAINT ck_payers_co_pay CHECK (co_pay_percent BETWEEN 0 AND 100)
);

CREATE TABLE hms.services (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(200) NOT NULL,
    department integer NOT NULL,
    income_account_code character varying(20) NOT NULL,
    price numeric(19,2) NOT NULL,
    item_code character varying(30),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_services PRIMARY KEY (id),
    CONSTRAINT ak_services_code UNIQUE (code),
    CONSTRAINT ck_services_price CHECK (price >= 0)
);

CREATE TABLE hms.appointments (
    id uuid NOT NULL,
    patient_id uuid NOT NULL,
    clinician character varying(100) NOT NULL,
    starts_at timestamp with time zone NOT NULL,
    minutes integer NOT NULL,
    reason character varying(500),
    branch character varying(50),
    status integer NOT NULL,
    visit_no character varying(20),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_appointments PRIMARY KEY (id),
    CONSTRAINT ck_appointments_minutes CHECK (minutes BETWEEN 5 AND 480),
    CONSTRAINT fk_appointments_patient_patient_id FOREIGN KEY (patient_id) REFERENCES hms.patients (id) ON DELETE RESTRICT
);

CREATE TABLE hms.patient_covers (
    id uuid NOT NULL,
    patient_id uuid NOT NULL,
    payer_code character varying(20) NOT NULL,
    member_no character varying(50) NOT NULL,
    valid_to date,
    CONSTRAINT pk_patient_covers PRIMARY KEY (id),
    CONSTRAINT fk_patient_covers_patients_patient_id FOREIGN KEY (patient_id) REFERENCES hms.patients (id) ON DELETE CASCADE,
    CONSTRAINT fk_patient_covers_payer_payer_code FOREIGN KEY (payer_code) REFERENCES hms.payers (code) ON DELETE RESTRICT
);

CREATE TABLE hms.payer_prices (
    id uuid NOT NULL,
    service_id uuid NOT NULL,
    payer_code character varying(20) NOT NULL,
    price numeric(19,2),
    excluded boolean NOT NULL,
    CONSTRAINT pk_payer_prices PRIMARY KEY (id),
    CONSTRAINT ck_payer_prices_one CHECK ((price IS NULL) = excluded AND (price IS NULL OR price >= 0)),
    CONSTRAINT fk_payer_prices_payers_payer_code FOREIGN KEY (payer_code) REFERENCES hms.payers (code) ON DELETE RESTRICT,
    CONSTRAINT fk_payer_prices_services_service_id FOREIGN KEY (service_id) REFERENCES hms.services (id) ON DELETE CASCADE
);

CREATE TABLE hms.wards (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    gender character varying(1),
    bed_count integer NOT NULL,
    bed_service_code character varying(30) NOT NULL,
    branch character varying(50),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_wards PRIMARY KEY (id),
    CONSTRAINT ck_wards_beds CHECK (bed_count BETWEEN 1 AND 500),
    CONSTRAINT fk_wards_services_bed_service_code FOREIGN KEY (bed_service_code) REFERENCES hms.services (code) ON DELETE RESTRICT
);

CREATE TABLE hms.visits (
    id uuid NOT NULL,
    visit_no character varying(20) NOT NULL,
    patient_id uuid NOT NULL,
    type integer NOT NULL,
    stage integer NOT NULL,
    payer_code character varying(20) NOT NULL,
    member_no character varying(50),
    pre_auth_no character varying(50),
    branch character varying(50),
    started_at timestamp with time zone NOT NULL,
    ward_id uuid,
    bed_no character varying(10),
    admitted_at timestamp with time zone,
    discharged_at timestamp with time zone,
    closed_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_visits PRIMARY KEY (id),
    CONSTRAINT fk_visits_patients_patient_id FOREIGN KEY (patient_id) REFERENCES hms.patients (id) ON DELETE RESTRICT,
    CONSTRAINT fk_visits_payers_payer_code FOREIGN KEY (payer_code) REFERENCES hms.payers (code) ON DELETE RESTRICT,
    CONSTRAINT fk_visits_ward_ward_id FOREIGN KEY (ward_id) REFERENCES hms.wards (id) ON DELETE RESTRICT
);

CREATE TABLE hms.clinical_notes (
    id uuid NOT NULL,
    visit_id uuid NOT NULL,
    kind integer NOT NULL,
    text character varying(8000) NOT NULL,
    written_by character varying(100) NOT NULL,
    written_at timestamp with time zone NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_clinical_notes PRIMARY KEY (id),
    CONSTRAINT fk_clinical_notes_visit_visit_id FOREIGN KEY (visit_id) REFERENCES hms.visits (id) ON DELETE RESTRICT
);

CREATE TABLE hms.diagnoses (
    id uuid NOT NULL,
    visit_id uuid NOT NULL,
    icd10code character varying(8) NOT NULL,
    description character varying(300) NOT NULL,
    is_primary boolean NOT NULL,
    diagnosed_by character varying(100) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_diagnoses PRIMARY KEY (id),
    CONSTRAINT fk_diagnoses_visit_visit_id FOREIGN KEY (visit_id) REFERENCES hms.visits (id) ON DELETE RESTRICT
);

CREATE TABLE hms.orders (
    id uuid NOT NULL,
    visit_id uuid NOT NULL,
    service_id uuid NOT NULL,
    department integer NOT NULL,
    quantity numeric(18,3) NOT NULL,
    instructions character varying(1000),
    ordered_by character varying(100) NOT NULL,
    ordered_at timestamp with time zone NOT NULL,
    status integer NOT NULL,
    result character varying(4000),
    abnormal boolean,
    result_by character varying(100),
    result_at timestamp with time zone,
    verified_by character varying(100),
    verified_at timestamp with time zone,
    stock_document character varying(30),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_orders PRIMARY KEY (id),
    CONSTRAINT ck_orders_quantity CHECK (quantity > 0),
    CONSTRAINT fk_orders_medical_service_service_id FOREIGN KEY (service_id) REFERENCES hms.services (id) ON DELETE RESTRICT,
    CONSTRAINT fk_orders_visit_visit_id FOREIGN KEY (visit_id) REFERENCES hms.visits (id) ON DELETE RESTRICT
);

CREATE TABLE hms.visit_invoices (
    id uuid NOT NULL,
    visit_id uuid NOT NULL,
    party integer NOT NULL,
    payer_code character varying(20) NOT NULL,
    invoice_number character varying(30) NOT NULL,
    amount numeric(19,2) NOT NULL,
    billed_on date NOT NULL,
    claim_status integer NOT NULL,
    claim_batch character varying(50),
    submitted_on date,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_visit_invoices PRIMARY KEY (id),
    CONSTRAINT fk_visit_invoices_visits_visit_id FOREIGN KEY (visit_id) REFERENCES hms.visits (id) ON DELETE RESTRICT
);

CREATE TABLE hms.vitals (
    id uuid NOT NULL,
    visit_id uuid NOT NULL,
    taken_at timestamp with time zone NOT NULL,
    temperature_c numeric(4,1),
    pulse integer,
    systolic integer,
    diastolic integer,
    respiratory_rate integer,
    sp_o2 integer,
    weight_kg numeric(6,2),
    height_cm numeric(5,1),
    taken_by character varying(100) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_vitals PRIMARY KEY (id),
    CONSTRAINT fk_vitals_visits_visit_id FOREIGN KEY (visit_id) REFERENCES hms.visits (id) ON DELETE RESTRICT
);

CREATE TABLE hms.charges (
    id uuid NOT NULL,
    visit_id uuid NOT NULL,
    service_id uuid NOT NULL,
    order_id uuid,
    description character varying(200) NOT NULL,
    income_account_code character varying(20) NOT NULL,
    department integer NOT NULL,
    quantity numeric(18,3) NOT NULL,
    unit_price numeric(19,2) NOT NULL,
    payer_share numeric(19,2) NOT NULL,
    charged_on date NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_charges PRIMARY KEY (id),
    CONSTRAINT ck_charges_amounts CHECK (quantity > 0 AND unit_price >= 0 AND payer_share >= 0),
    CONSTRAINT fk_charges_clinical_order_order_id FOREIGN KEY (order_id) REFERENCES hms.orders (id) ON DELETE RESTRICT,
    CONSTRAINT fk_charges_medical_service_service_id FOREIGN KEY (service_id) REFERENCES hms.services (id) ON DELETE RESTRICT,
    CONSTRAINT fk_charges_visit_visit_id FOREIGN KEY (visit_id) REFERENCES hms.visits (id) ON DELETE RESTRICT
);

CREATE INDEX ix_appointments_clinician_starts_at ON hms.appointments (clinician, starts_at);

CREATE INDEX ix_appointments_patient_id ON hms.appointments (patient_id);

CREATE INDEX ix_audit_log_changed_at ON hms.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON hms.audit_log (entity_type, entity_id);

CREATE INDEX ix_charges_charged_on ON hms.charges (charged_on);

CREATE INDEX ix_charges_order_id ON hms.charges (order_id);

CREATE INDEX ix_charges_service_id ON hms.charges (service_id);

CREATE INDEX ix_charges_visit_id ON hms.charges (visit_id);

CREATE INDEX ix_clinical_notes_visit_id ON hms.clinical_notes (visit_id);

CREATE INDEX ix_diagnoses_icd10code ON hms.diagnoses (icd10code);

CREATE UNIQUE INDEX ix_diagnoses_visit_id_icd10code ON hms.diagnoses (visit_id, icd10code);

CREATE INDEX ix_orders_department_status ON hms.orders (department, status);

CREATE INDEX ix_orders_service_id ON hms.orders (service_id);

CREATE INDEX ix_orders_visit_id ON hms.orders (visit_id);

CREATE UNIQUE INDEX ix_patient_covers_patient_id_payer_code ON hms.patient_covers (patient_id, payer_code);

CREATE INDEX ix_patient_covers_payer_code ON hms.patient_covers (payer_code);

CREATE UNIQUE INDEX ix_patients_customer_code ON hms.patients (customer_code);

CREATE INDEX ix_patients_national_id ON hms.patients (national_id);

CREATE UNIQUE INDEX ix_patients_patient_no ON hms.patients (patient_no);

CREATE INDEX ix_payer_prices_payer_code ON hms.payer_prices (payer_code);

CREATE UNIQUE INDEX ix_payer_prices_service_id_payer_code ON hms.payer_prices (service_id, payer_code);

CREATE UNIQUE INDEX ix_payers_code ON hms.payers (code);

CREATE UNIQUE INDEX ix_services_code ON hms.services (code);

CREATE INDEX ix_visit_invoices_payer_code_claim_status_billed_on ON hms.visit_invoices (payer_code, claim_status, billed_on);

CREATE UNIQUE INDEX ix_visit_invoices_visit_id_party ON hms.visit_invoices (visit_id, party);

CREATE INDEX ix_visits_payer_code ON hms.visits (payer_code);

CREATE UNIQUE INDEX ix_visits_visit_no ON hms.visits (visit_no);

CREATE UNIQUE INDEX ux_visits_bed_taken ON hms.visits (ward_id, bed_no) WHERE admitted_at IS NOT NULL AND discharged_at IS NULL;

CREATE UNIQUE INDEX ux_visits_one_open ON hms.visits (patient_id) WHERE closed_at IS NULL;

CREATE INDEX ix_vitals_visit_id ON hms.vitals (visit_id);

CREATE INDEX ix_wards_bed_service_code ON hms.wards (bed_service_code);

CREATE UNIQUE INDEX ix_wards_code ON hms.wards (code);
