-- AddDutyAndBoarding (edu). Generated from the EF model on 2026-12-21; reviewed by: Claude (new tables + one column with a default)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE edu.fee_lines ADD boarders_only boolean NOT NULL DEFAULT FALSE;

CREATE TABLE edu.dormitories (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    gender character varying(1),
    capacity integer NOT NULL,
    campus character varying(20),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_dormitories PRIMARY KEY (id),
    CONSTRAINT ck_dormitories_capacity CHECK (capacity BETWEEN 1 AND 2000)
);

CREATE TABLE edu.duty_rosters (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(100) NOT NULL,
    term_id uuid NOT NULL,
    start_date date NOT NULL,
    end_date date NOT NULL,
    teachers_per_slot integer NOT NULL,
    slot_length character varying(10) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_duty_rosters PRIMARY KEY (id),
    CONSTRAINT ck_duty_rosters_valid CHECK (teachers_per_slot BETWEEN 1 AND 20 AND end_date >= start_date),
    CONSTRAINT fk_duty_rosters_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.exeats (
    id uuid NOT NULL,
    student_id uuid NOT NULL,
    left_at timestamp with time zone NOT NULL,
    expected_back timestamp with time zone NOT NULL,
    reason character varying(200) NOT NULL,
    collected_by character varying(150),
    returned_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_exeats PRIMARY KEY (id),
    CONSTRAINT ck_exeats_times CHECK (expected_back > left_at AND (returned_at IS NULL OR returned_at >= left_at)),
    CONSTRAINT fk_exeats_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT
);

CREATE TABLE edu.boarding_allocations (
    id uuid NOT NULL,
    student_id uuid NOT NULL,
    term_id uuid NOT NULL,
    dormitory_id uuid NOT NULL,
    bed_no character varying(10),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_boarding_allocations PRIMARY KEY (id),
    CONSTRAINT fk_boarding_allocations_dormitory_dormitory_id FOREIGN KEY (dormitory_id) REFERENCES edu.dormitories (id) ON DELETE RESTRICT,
    CONSTRAINT fk_boarding_allocations_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT,
    CONSTRAINT fk_boarding_allocations_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.duty_assignments (
    id uuid NOT NULL,
    roster_id uuid NOT NULL,
    from_date date NOT NULL,
    to_date date NOT NULL,
    staff_no character varying(20) NOT NULL,
    teacher_name character varying(150) NOT NULL,
    CONSTRAINT pk_duty_assignments PRIMARY KEY (id),
    CONSTRAINT ck_duty_assignments_dates CHECK (to_date >= from_date),
    CONSTRAINT fk_duty_assignments_duty_roster_roster_id FOREIGN KEY (roster_id) REFERENCES edu.duty_rosters (id) ON DELETE RESTRICT
);

CREATE INDEX ix_boarding_allocations_dormitory_id ON edu.boarding_allocations (dormitory_id);

CREATE UNIQUE INDEX ix_boarding_allocations_student_id_term_id ON edu.boarding_allocations (student_id, term_id);

CREATE UNIQUE INDEX ix_boarding_allocations_term_id_dormitory_id_bed_no ON edu.boarding_allocations (term_id, dormitory_id, bed_no) WHERE bed_no IS NOT NULL;

CREATE UNIQUE INDEX ix_dormitories_code ON edu.dormitories (code);

CREATE INDEX ix_duty_assignments_from_date_to_date ON edu.duty_assignments (from_date, to_date);

CREATE UNIQUE INDEX ix_duty_assignments_roster_id_from_date_staff_no ON edu.duty_assignments (roster_id, from_date, staff_no);

CREATE UNIQUE INDEX ix_duty_rosters_code ON edu.duty_rosters (code);

CREATE INDEX ix_duty_rosters_term_id ON edu.duty_rosters (term_id);

CREATE UNIQUE INDEX ux_exeats_one_open ON edu.exeats (student_id) WHERE returned_at IS NULL;
