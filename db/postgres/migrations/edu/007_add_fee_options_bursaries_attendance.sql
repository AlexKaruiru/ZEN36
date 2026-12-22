-- AddFeeOptionsBursariesAttendance (edu). Generated from the EF model on 2026-12-22; reviewed by: Claude (fee_billings rows before this have no items and count as fully billed)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DROP INDEX edu.ix_fee_billings_term_id_student_id;

ALTER TABLE edu.fee_lines ADD optional boolean NOT NULL DEFAULT FALSE;

ALTER TABLE edu.fee_billings ADD discount numeric(19,2) NOT NULL DEFAULT 0.0;

ALTER TABLE edu.fee_billings ADD fixed_discount numeric(19,2) NOT NULL DEFAULT 0.0;

ALTER TABLE edu.fee_billings ADD sequence integer NOT NULL DEFAULT 1;

CREATE TABLE edu.attendance_marks (
    id uuid NOT NULL,
    date date NOT NULL,
    stream_id uuid NOT NULL,
    student_id uuid NOT NULL,
    status integer NOT NULL,
    note character varying(200),
    taken_by character varying(100) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_attendance_marks PRIMARY KEY (id),
    CONSTRAINT ck_attendance_marks_status CHECK (status BETWEEN 1 AND 4),
    CONSTRAINT fk_attendance_marks_class_stream_stream_id FOREIGN KEY (stream_id) REFERENCES edu.streams (id) ON DELETE RESTRICT,
    CONSTRAINT fk_attendance_marks_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT
);

CREATE TABLE edu.bursaries (
    id uuid NOT NULL,
    term_id uuid NOT NULL,
    student_id uuid NOT NULL,
    name character varying(100) NOT NULL,
    percent numeric(5,2),
    amount numeric(19,2),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_bursaries PRIMARY KEY (id),
    CONSTRAINT ck_bursaries_one_kind CHECK ((percent IS NULL) <> (amount IS NULL) AND (percent IS NULL OR (percent > 0 AND percent <= 100)) AND (amount IS NULL OR amount > 0)),
    CONSTRAINT fk_bursaries_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT,
    CONSTRAINT fk_bursaries_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.fee_billing_items (
    id uuid NOT NULL,
    billing_id uuid NOT NULL,
    description character varying(200) NOT NULL,
    charged numeric(19,2) NOT NULL,
    CONSTRAINT pk_fee_billing_items PRIMARY KEY (id),
    CONSTRAINT ck_fee_billing_items_charged CHECK (charged >= 0),
    CONSTRAINT fk_fee_billing_items_fee_billings_billing_id FOREIGN KEY (billing_id) REFERENCES edu.fee_billings (id) ON DELETE CASCADE
);

CREATE TABLE edu.fee_opt_ins (
    id uuid NOT NULL,
    term_id uuid NOT NULL,
    student_id uuid NOT NULL,
    item character varying(200) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_fee_opt_ins PRIMARY KEY (id),
    CONSTRAINT fk_fee_opt_ins_student_student_id FOREIGN KEY (student_id) REFERENCES edu.students (id) ON DELETE RESTRICT,
    CONSTRAINT fk_fee_opt_ins_term_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_fee_billings_term_id_student_id_sequence ON edu.fee_billings (term_id, student_id, sequence);

ALTER TABLE edu.fee_billings ADD CONSTRAINT ck_fee_billings_sequence CHECK (sequence >= 1);

CREATE UNIQUE INDEX ix_attendance_marks_date_student_id ON edu.attendance_marks (date, student_id);

CREATE INDEX ix_attendance_marks_stream_id_date ON edu.attendance_marks (stream_id, date);

CREATE INDEX ix_attendance_marks_student_id ON edu.attendance_marks (student_id);

CREATE INDEX ix_bursaries_student_id ON edu.bursaries (student_id);

CREATE UNIQUE INDEX ix_bursaries_term_id_student_id_name ON edu.bursaries (term_id, student_id, name);

CREATE INDEX ix_fee_billing_items_billing_id ON edu.fee_billing_items (billing_id);

CREATE INDEX ix_fee_opt_ins_student_id ON edu.fee_opt_ins (student_id);

CREATE UNIQUE INDEX ix_fee_opt_ins_term_id_student_id_item ON edu.fee_opt_ins (term_id, student_id, item);
