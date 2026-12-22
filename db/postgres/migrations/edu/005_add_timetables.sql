-- AddTimetables (edu). Generated from the EF model on 2026-12-21; reviewed by: Claude (new tables + one nullable column)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE edu.subjects ADD department character varying(50);

CREATE TABLE edu.timetables (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(100) NOT NULL,
    term_id uuid NOT NULL,
    year integer NOT NULL,
    days_per_week integer NOT NULL,
    periods_per_day integer NOT NULL,
    max_subject_per_day integer NOT NULL,
    teacher_max_per_day integer NOT NULL,
    published_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_timetables PRIMARY KEY (id),
    CONSTRAINT ck_timetables_shape CHECK (days_per_week BETWEEN 1 AND 6 AND periods_per_day BETWEEN 1 AND 14),
    CONSTRAINT fk_timetables_terms_term_id FOREIGN KEY (term_id) REFERENCES edu.terms (id) ON DELETE RESTRICT
);

CREATE TABLE edu.lesson_covers (
    id uuid NOT NULL,
    timetable_id uuid NOT NULL,
    date date NOT NULL,
    period integer NOT NULL,
    stream_id uuid NOT NULL,
    subject_id uuid NOT NULL,
    absent_staff_no character varying(20) NOT NULL,
    cover_staff_no character varying(20),
    cover_name character varying(150),
    CONSTRAINT pk_lesson_covers PRIMARY KEY (id),
    CONSTRAINT fk_lesson_covers_streams_stream_id FOREIGN KEY (stream_id) REFERENCES edu.streams (id) ON DELETE RESTRICT,
    CONSTRAINT fk_lesson_covers_subject_subject_id FOREIGN KEY (subject_id) REFERENCES edu.subjects (id) ON DELETE RESTRICT,
    CONSTRAINT fk_lesson_covers_timetable_timetable_id FOREIGN KEY (timetable_id) REFERENCES edu.timetables (id) ON DELETE RESTRICT
);

CREATE TABLE edu.teacher_unavailability (
    id uuid NOT NULL,
    timetable_id uuid NOT NULL,
    staff_no character varying(20) NOT NULL,
    day integer NOT NULL,
    period integer,
    CONSTRAINT pk_teacher_unavailability PRIMARY KEY (id),
    CONSTRAINT fk_teacher_unavailability_timetable_timetable_id FOREIGN KEY (timetable_id) REFERENCES edu.timetables (id) ON DELETE RESTRICT
);

CREATE TABLE edu.timetable_lessons (
    id uuid NOT NULL,
    timetable_id uuid NOT NULL,
    day integer NOT NULL,
    period integer NOT NULL,
    stream_id uuid NOT NULL,
    subject_id uuid NOT NULL,
    staff_no character varying(20) NOT NULL,
    teacher_name character varying(150) NOT NULL,
    CONSTRAINT pk_timetable_lessons PRIMARY KEY (id),
    CONSTRAINT ck_timetable_lessons_slot CHECK (day BETWEEN 1 AND 6 AND period BETWEEN 1 AND 14),
    CONSTRAINT fk_timetable_lessons_streams_stream_id FOREIGN KEY (stream_id) REFERENCES edu.streams (id) ON DELETE RESTRICT,
    CONSTRAINT fk_timetable_lessons_subjects_subject_id FOREIGN KEY (subject_id) REFERENCES edu.subjects (id) ON DELETE RESTRICT,
    CONSTRAINT fk_timetable_lessons_timetables_timetable_id FOREIGN KEY (timetable_id) REFERENCES edu.timetables (id) ON DELETE RESTRICT
);

CREATE TABLE edu.timetable_requirements (
    id uuid NOT NULL,
    timetable_id uuid NOT NULL,
    stream_id uuid NOT NULL,
    subject_id uuid NOT NULL,
    lessons_per_week integer NOT NULL,
    CONSTRAINT pk_timetable_requirements PRIMARY KEY (id),
    CONSTRAINT ck_timetable_requirements_lessons CHECK (lessons_per_week BETWEEN 1 AND 40),
    CONSTRAINT fk_timetable_requirements_streams_stream_id FOREIGN KEY (stream_id) REFERENCES edu.streams (id) ON DELETE RESTRICT,
    CONSTRAINT fk_timetable_requirements_subjects_subject_id FOREIGN KEY (subject_id) REFERENCES edu.subjects (id) ON DELETE RESTRICT,
    CONSTRAINT fk_timetable_requirements_timetables_timetable_id FOREIGN KEY (timetable_id) REFERENCES edu.timetables (id) ON DELETE RESTRICT
);

CREATE INDEX ix_lesson_covers_stream_id ON edu.lesson_covers (stream_id);

CREATE INDEX ix_lesson_covers_subject_id ON edu.lesson_covers (subject_id);

CREATE UNIQUE INDEX ix_lesson_covers_timetable_id_date_period_cover_staff_no ON edu.lesson_covers (timetable_id, date, period, cover_staff_no) WHERE cover_staff_no IS NOT NULL;

CREATE UNIQUE INDEX ix_lesson_covers_timetable_id_date_period_stream_id ON edu.lesson_covers (timetable_id, date, period, stream_id);

CREATE UNIQUE INDEX ix_teacher_unavailability_timetable_id_staff_no_day_period ON edu.teacher_unavailability (timetable_id, staff_no, day, period) NULLS NOT DISTINCT;

CREATE INDEX ix_timetable_lessons_stream_id ON edu.timetable_lessons (stream_id);

CREATE INDEX ix_timetable_lessons_subject_id ON edu.timetable_lessons (subject_id);

CREATE UNIQUE INDEX ix_timetable_lessons_timetable_id_day_period_staff_no ON edu.timetable_lessons (timetable_id, day, period, staff_no);

CREATE UNIQUE INDEX ix_timetable_lessons_timetable_id_day_period_stream_id ON edu.timetable_lessons (timetable_id, day, period, stream_id);

CREATE INDEX ix_timetable_requirements_stream_id ON edu.timetable_requirements (stream_id);

CREATE INDEX ix_timetable_requirements_subject_id ON edu.timetable_requirements (subject_id);

CREATE UNIQUE INDEX ix_timetable_requirements_timetable_id_stream_id_subject_id ON edu.timetable_requirements (timetable_id, stream_id, subject_id);

CREATE UNIQUE INDEX ix_timetables_code ON edu.timetables (code);

CREATE INDEX ix_timetables_term_id ON edu.timetables (term_id);
