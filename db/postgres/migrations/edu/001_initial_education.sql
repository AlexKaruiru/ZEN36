-- InitialEducation (edu). Generated from the EF model on 2026-12-21; reviewed by: Claude (new tables only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'edu') THEN
        CREATE SCHEMA edu;
    END IF;
END $EF$;

CREATE TABLE edu.audit_log (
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

CREATE TABLE edu.grades (
    id uuid NOT NULL,
    code character varying(10) NOT NULL,
    name character varying(100) NOT NULL,
    level integer NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_grades PRIMARY KEY (id)
);

CREATE TABLE edu.grading_scales (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_grading_scales PRIMARY KEY (id)
);

CREATE TABLE edu.students (
    id uuid NOT NULL,
    admission_no character varying(12) NOT NULL,
    first_name character varying(60) NOT NULL,
    last_name character varying(60) NOT NULL,
    other_names character varying(100),
    gender character varying(1),
    date_of_birth date,
    guardian_name character varying(150),
    guardian_phone character varying(30),
    guardian_email character varying(200),
    admitted_on date NOT NULL,
    status character varying(20) NOT NULL,
    left_on date,
    customer_code character varying(20) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_students PRIMARY KEY (id),
    CONSTRAINT ck_students_left CHECK ((status = 'Active') = (left_on IS NULL))
);

CREATE TABLE edu.subjects (
    id uuid NOT NULL,
    code character varying(10) NOT NULL,
    name character varying(100) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_subjects PRIMARY KEY (id)
);

CREATE TABLE edu.terms (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    year integer NOT NULL,
    number integer NOT NULL,
    name character varying(100) NOT NULL,
    start_date date NOT NULL,
    end_date date NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_terms PRIMARY KEY (id),
    CONSTRAINT ck_terms_valid CHECK (number BETWEEN 1 AND 4 AND end_date >= start_date)
);

CREATE TABLE edu.streams (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    grade_id uuid NOT NULL,
    name character varying(50) NOT NULL,
    campus character varying(20),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_streams PRIMARY KEY (id),
    CONSTRAINT fk_streams_grade_grade_id FOREIGN KEY (grade_id) REFERENCES edu.grades (id) ON DELETE RESTRICT
);

CREATE TABLE edu.grade_bands (
    id uuid NOT NULL,
    scale_id uuid NOT NULL,
    min numeric(5,2) NOT NULL,
    grade character varying(5) NOT NULL,
    points numeric(5,2) NOT NULL,
    remark character varying(100),
    CONSTRAINT pk_grade_bands PRIMARY KEY (id),
    CONSTRAINT ck_grade_bands_range CHECK (min BETWEEN 0 AND 100 AND points >= 0),
    CONSTRAINT fk_grade_bands_grading_scales_scale_id FOREIGN KEY (scale_id) REFERENCES edu.grading_scales (id) ON DELETE RESTRICT
);

CREATE TABLE edu.combinations (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(100) NOT NULL,
    year integer NOT NULL,
    term_id uuid,
    scale_code character varying(20) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_combinations PRIMARY KEY (id),
    CONSTRAINT fk_combinations_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.exams (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(100) NOT NULL,
    term_id uuid NOT NULL,
    year integer NOT NULL,
    sat_on date NOT NULL,
    out_of numeric(7,2) NOT NULL,
    scale_code character varying(20) NOT NULL,
    published_at timestamp with time zone,
    published_by character varying(100),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_exams PRIMARY KEY (id),
    CONSTRAINT ck_exams_out_of CHECK (out_of > 0 AND out_of <= 1000),
    CONSTRAINT fk_exams_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.fee_billings (
    id uuid NOT NULL,
    term_id uuid NOT NULL,
    student_id uuid NOT NULL,
    invoice_number character varying(30) NOT NULL,
    amount numeric(19,2) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_fee_billings PRIMARY KEY (id),
    CONSTRAINT fk_fee_billings_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT,
    CONSTRAINT fk_fee_billings_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.fee_structures (
    id uuid NOT NULL,
    term_id uuid NOT NULL,
    grade_id uuid NOT NULL,
    billed boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_fee_structures PRIMARY KEY (id),
    CONSTRAINT fk_fee_structures_grade_grade_id FOREIGN KEY (grade_id) REFERENCES edu.grades (id) ON DELETE RESTRICT,
    CONSTRAINT fk_fee_structures_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.enrolments (
    id uuid NOT NULL,
    student_id uuid NOT NULL,
    year integer NOT NULL,
    stream_id uuid NOT NULL,
    CONSTRAINT pk_enrolments PRIMARY KEY (id),
    CONSTRAINT fk_enrolments_streams_stream_id FOREIGN KEY (stream_id) REFERENCES edu.streams (id) ON DELETE RESTRICT,
    CONSTRAINT fk_enrolments_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT
);

CREATE TABLE edu.teaching_assignments (
    id uuid NOT NULL,
    year integer NOT NULL,
    stream_id uuid NOT NULL,
    subject_id uuid,
    staff_no character varying(20) NOT NULL,
    teacher_name character varying(150) NOT NULL,
    user_name character varying(100),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_teaching_assignments PRIMARY KEY (id),
    CONSTRAINT fk_teaching_assignments_streams_stream_id FOREIGN KEY (stream_id) REFERENCES edu.streams (id) ON DELETE RESTRICT,
    CONSTRAINT fk_teaching_assignments_subjects_subject_id FOREIGN KEY (subject_id) REFERENCES edu.subjects (id) ON DELETE RESTRICT
);

CREATE TABLE edu.combination_parts (
    id uuid NOT NULL,
    combination_id uuid NOT NULL,
    exam_id uuid NOT NULL,
    weight numeric(5,2) NOT NULL,
    CONSTRAINT pk_combination_parts PRIMARY KEY (id),
    CONSTRAINT ck_combination_parts_weight CHECK (weight > 0 AND weight <= 100),
    CONSTRAINT fk_combination_parts_combinations_combination_id FOREIGN KEY (combination_id) REFERENCES edu.combinations (id) ON DELETE RESTRICT,
    CONSTRAINT fk_combination_parts_exam_exam_id FOREIGN KEY (exam_id) REFERENCES edu.exams (id) ON DELETE RESTRICT
);

CREATE TABLE edu.marks (
    id uuid NOT NULL,
    exam_id uuid NOT NULL,
    student_id uuid NOT NULL,
    subject_id uuid NOT NULL,
    score numeric(7,2) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_marks PRIMARY KEY (id),
    CONSTRAINT ck_marks_score CHECK (score >= 0),
    CONSTRAINT fk_marks_exams_exam_id FOREIGN KEY (exam_id) REFERENCES edu.exams (id) ON DELETE RESTRICT,
    CONSTRAINT fk_marks_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT,
    CONSTRAINT fk_marks_subject_subject_id FOREIGN KEY (subject_id) REFERENCES edu.subjects (id) ON DELETE RESTRICT
);

CREATE TABLE edu.fee_lines (
    id uuid NOT NULL,
    structure_id uuid NOT NULL,
    description character varying(200) NOT NULL,
    income_account_code character varying(20) NOT NULL,
    amount numeric(19,2) NOT NULL,
    CONSTRAINT pk_fee_lines PRIMARY KEY (id),
    CONSTRAINT ck_fee_lines_amount CHECK (amount > 0),
    CONSTRAINT fk_fee_lines_fee_structures_structure_id FOREIGN KEY (structure_id) REFERENCES edu.fee_structures (id) ON DELETE CASCADE
);

CREATE INDEX ix_audit_log_changed_at ON edu.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON edu.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_combination_parts_combination_id_exam_id ON edu.combination_parts (combination_id, exam_id);

CREATE INDEX ix_combination_parts_exam_id ON edu.combination_parts (exam_id);

CREATE UNIQUE INDEX ix_combinations_code ON edu.combinations (code);

CREATE INDEX ix_combinations_term_id ON edu.combinations (term_id);

CREATE INDEX ix_enrolments_stream_id ON edu.enrolments (stream_id);

CREATE UNIQUE INDEX ix_enrolments_student_id_year ON edu.enrolments (student_id, year);

CREATE INDEX ix_enrolments_year_stream_id ON edu.enrolments (year, stream_id);

CREATE UNIQUE INDEX ix_exams_code ON edu.exams (code);

CREATE INDEX ix_exams_term_id ON edu.exams (term_id);

CREATE INDEX ix_exams_year ON edu.exams (year);

CREATE INDEX ix_fee_billings_student_id ON edu.fee_billings (student_id);

CREATE UNIQUE INDEX ix_fee_billings_term_id_student_id ON edu.fee_billings (term_id, student_id);

CREATE INDEX ix_fee_lines_structure_id ON edu.fee_lines (structure_id);

CREATE INDEX ix_fee_structures_grade_id ON edu.fee_structures (grade_id);

CREATE UNIQUE INDEX ix_fee_structures_term_id_grade_id ON edu.fee_structures (term_id, grade_id);

CREATE UNIQUE INDEX ix_grade_bands_scale_id_min ON edu.grade_bands (scale_id, min);

CREATE UNIQUE INDEX ix_grades_code ON edu.grades (code);

CREATE UNIQUE INDEX ix_grading_scales_code ON edu.grading_scales (code);

CREATE UNIQUE INDEX ix_marks_exam_id_student_id_subject_id ON edu.marks (exam_id, student_id, subject_id);

CREATE INDEX ix_marks_student_id ON edu.marks (student_id);

CREATE INDEX ix_marks_subject_id ON edu.marks (subject_id);

CREATE UNIQUE INDEX ix_streams_code ON edu.streams (code);

CREATE UNIQUE INDEX ix_streams_grade_id_name ON edu.streams (grade_id, name);

CREATE UNIQUE INDEX ix_students_admission_no ON edu.students (admission_no);

CREATE UNIQUE INDEX ix_students_customer_code ON edu.students (customer_code);

CREATE UNIQUE INDEX ix_subjects_code ON edu.subjects (code);

CREATE INDEX ix_teaching_assignments_stream_id ON edu.teaching_assignments (stream_id);

CREATE INDEX ix_teaching_assignments_subject_id ON edu.teaching_assignments (subject_id);

CREATE UNIQUE INDEX ix_teaching_assignments_year_stream_id_subject_id ON edu.teaching_assignments (year, stream_id, subject_id) NULLS NOT DISTINCT;

CREATE UNIQUE INDEX ix_terms_code ON edu.terms (code);

CREATE UNIQUE INDEX ix_terms_year_number ON edu.terms (year, number);
