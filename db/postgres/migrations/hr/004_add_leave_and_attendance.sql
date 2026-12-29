-- AddLeaveAndAttendance (hr). Generated from the EF model on 2026-12-29; reviewed by: Claude (new tables; new employee columns are empty or false)

ALTER TABLE hr.employees ADD device_number character varying(20);

ALTER TABLE hr.employees ADD may_work_remotely boolean NOT NULL DEFAULT FALSE;

ALTER TABLE hr.employees ADD phone character varying(20);

ALTER TABLE hr.employees ADD user_name character varying(100);

CREATE TABLE hr.attendance_notes (
    id uuid NOT NULL,
    employee_id uuid NOT NULL,
    day date NOT NULL,
    mark character varying(20) NOT NULL,
    note character varying(300),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_attendance_notes PRIMARY KEY (id),
    CONSTRAINT fk_attendance_notes_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT
);

CREATE TABLE hr.clock_pins (
    id uuid NOT NULL,
    employee_id uuid NOT NULL,
    hash character varying(64) NOT NULL,
    failures integer NOT NULL,
    closed_until timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_clock_pins PRIMARY KEY (id),
    CONSTRAINT fk_clock_pins_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT
);

CREATE TABLE hr.holidays (
    id uuid NOT NULL,
    date date NOT NULL,
    name character varying(100) NOT NULL,
    every_year boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_holidays PRIMARY KEY (id)
);

CREATE TABLE hr.leave_types (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    days_per_year numeric(7,2),
    is_paid boolean NOT NULL,
    counts_all_days boolean NOT NULL,
    carry_over_days numeric(7,2) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_leave_types PRIMARY KEY (id),
    CONSTRAINT ck_leave_types_days CHECK ((days_per_year IS NULL OR days_per_year > 0) AND carry_over_days >= 0)
);

CREATE TABLE hr.work_days (
    id uuid NOT NULL,
    day character varying(10) NOT NULL,
    from_time time without time zone,
    to_time time without time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_work_days PRIMARY KEY (id),
    CONSTRAINT ck_work_days_times CHECK ((from_time IS NULL AND to_time IS NULL) OR from_time < to_time)
);

CREATE TABLE hr.work_places (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    latitude double precision,
    longitude double precision,
    radius_meters integer NOT NULL,
    scan_needs_location boolean NOT NULL,
    is_active boolean NOT NULL,
    scan_secret character varying(64) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_work_places PRIMARY KEY (id),
    CONSTRAINT ck_work_places_point CHECK ((latitude IS NULL) = (longitude IS NULL) AND radius_meters > 0)
);

CREATE TABLE hr.leave_adjustments (
    id uuid NOT NULL,
    employee_id uuid NOT NULL,
    type_id uuid NOT NULL,
    year integer NOT NULL,
    days numeric(7,2) NOT NULL,
    is_carry_over boolean NOT NULL,
    reason character varying(500) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_leave_adjustments PRIMARY KEY (id),
    CONSTRAINT fk_leave_adjustments_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT,
    CONSTRAINT fk_leave_adjustments_leave_type_type_id FOREIGN KEY (type_id) REFERENCES hr.leave_types (id) ON DELETE RESTRICT
);

CREATE TABLE hr.leave_requests (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    employee_id uuid NOT NULL,
    employee_code character varying(20) NOT NULL,
    employee_name character varying(200) NOT NULL,
    type_id uuid NOT NULL,
    type_name character varying(100) NOT NULL,
    from_date date NOT NULL,
    to_date date NOT NULL,
    portion numeric(3,2) NOT NULL,
    start_time time without time zone,
    days numeric(7,2) NOT NULL,
    reason character varying(500),
    cancelled_at timestamp with time zone,
    cancelled_by character varying(100),
    cancel_reason character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    maker character varying(100),
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_leave_requests PRIMARY KEY (id),
    CONSTRAINT ck_leave_requests_days CHECK (from_date <= to_date AND days > 0 AND (portion = 1 OR (portion IN (0.25, 0.5, 0.75) AND from_date = to_date))),
    CONSTRAINT fk_leave_requests_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT,
    CONSTRAINT fk_leave_requests_leave_type_type_id FOREIGN KEY (type_id) REFERENCES hr.leave_types (id) ON DELETE RESTRICT
);

CREATE TABLE hr.clock_devices (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    kind character varying(20) NOT NULL,
    place_id uuid,
    key_hash character varying(64) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_clock_devices PRIMARY KEY (id),
    CONSTRAINT fk_clock_devices_work_place_place_id FOREIGN KEY (place_id) REFERENCES hr.work_places (id) ON DELETE RESTRICT
);

CREATE TABLE hr.clock_events (
    id uuid NOT NULL,
    employee_id uuid NOT NULL,
    day date NOT NULL,
    clocked_at timestamp with time zone NOT NULL,
    direction character varying(5) NOT NULL,
    method character varying(20) NOT NULL,
    place_id uuid,
    device_id uuid,
    external_id character varying(100),
    latitude double precision,
    longitude double precision,
    accuracy_meters integer,
    distance_meters integer,
    note character varying(300),
    voided_at timestamp with time zone,
    voided_by character varying(100),
    void_reason character varying(300),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_clock_events PRIMARY KEY (id),
    CONSTRAINT fk_clock_events_clock_devices_device_id FOREIGN KEY (device_id) REFERENCES hr.clock_devices (id) ON DELETE RESTRICT,
    CONSTRAINT fk_clock_events_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT,
    CONSTRAINT fk_clock_events_work_place_place_id FOREIGN KEY (place_id) REFERENCES hr.work_places (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_employees_device_number ON hr.employees (device_number);

CREATE UNIQUE INDEX ix_employees_phone ON hr.employees (phone);

CREATE UNIQUE INDEX ix_employees_user_name ON hr.employees (user_name);

CREATE INDEX ix_attendance_notes_day ON hr.attendance_notes (day);

CREATE UNIQUE INDEX ix_attendance_notes_employee_id_day ON hr.attendance_notes (employee_id, day);

CREATE UNIQUE INDEX ix_clock_devices_code ON hr.clock_devices (code);

CREATE INDEX ix_clock_devices_place_id ON hr.clock_devices (place_id);

CREATE INDEX ix_clock_events_day ON hr.clock_events (day);

CREATE UNIQUE INDEX ix_clock_events_device_id_external_id ON hr.clock_events (device_id, external_id) WHERE external_id IS NOT NULL;

CREATE INDEX ix_clock_events_employee_id_clocked_at ON hr.clock_events (employee_id, clocked_at);

CREATE INDEX ix_clock_events_place_id ON hr.clock_events (place_id);

CREATE UNIQUE INDEX ix_clock_pins_employee_id ON hr.clock_pins (employee_id);

CREATE INDEX ix_holidays_date ON hr.holidays (date);

CREATE UNIQUE INDEX ix_leave_adjustments_employee_id_type_id_year ON hr.leave_adjustments (employee_id, type_id, year) WHERE is_carry_over;

CREATE INDEX ix_leave_adjustments_type_id ON hr.leave_adjustments (type_id);

CREATE INDEX ix_leave_adjustments_year ON hr.leave_adjustments (year);

CREATE INDEX ix_leave_requests_employee_id_from_date ON hr.leave_requests (employee_id, from_date);

CREATE INDEX ix_leave_requests_from_date ON hr.leave_requests (from_date);

CREATE UNIQUE INDEX ix_leave_requests_number ON hr.leave_requests (number);

CREATE INDEX ix_leave_requests_type_id ON hr.leave_requests (type_id);

CREATE UNIQUE INDEX ix_leave_types_code ON hr.leave_types (code);

CREATE UNIQUE INDEX ix_work_days_day ON hr.work_days (day);

CREATE UNIQUE INDEX ix_work_places_code ON hr.work_places (code);
