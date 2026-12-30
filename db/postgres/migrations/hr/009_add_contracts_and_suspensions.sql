-- AddContractsAndSuspensions (hr). Generated from the EF model on 2026-12-30; reviewed by: Claude (old payslips: no days suspended)

ALTER TABLE hr.payslips ADD suspended_days numeric(7,2) NOT NULL DEFAULT 0.0;

ALTER TABLE hr.employees ADD previous_code character varying(20);

CREATE TABLE hr.staff_contracts (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    employee_id uuid NOT NULL,
    employee_code character varying(20) NOT NULL,
    employee_name character varying(200) NOT NULL,
    kind character varying(20) NOT NULL,
    starts_on date NOT NULL,
    ends_on date,
    probation_ends_on date,
    confirmed_on date,
    confirmed_by character varying(100),
    note character varying(500),
    cancelled_at timestamp with time zone,
    cancelled_by character varying(100),
    cancel_reason character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_staff_contracts PRIMARY KEY (id),
    CONSTRAINT ck_staff_contracts_dates CHECK ((ends_on IS NULL) = (kind = 'Permanent') AND (ends_on IS NULL OR ends_on >= starts_on) AND (probation_ends_on IS NULL OR probation_ends_on >= starts_on)),
    CONSTRAINT fk_staff_contracts_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT
);

CREATE TABLE hr.suspensions (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    employee_id uuid NOT NULL,
    employee_code character varying(20) NOT NULL,
    employee_name character varying(200) NOT NULL,
    from_date date NOT NULL,
    expected_until date,
    pay_percent integer NOT NULL,
    close_sign_in boolean NOT NULL,
    reason character varying(500) NOT NULL,
    ended_on date,
    outcome character varying(20),
    end_note character varying(500),
    ended_at timestamp with time zone,
    ended_by character varying(100),
    cancelled_at timestamp with time zone,
    cancelled_by character varying(100),
    cancel_reason character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_suspensions PRIMARY KEY (id),
    CONSTRAINT ck_suspensions_values CHECK (pay_percent BETWEEN 0 AND 100 AND (ended_on IS NULL OR ended_on >= from_date) AND (ended_on IS NULL) = (outcome IS NULL)),
    CONSTRAINT fk_suspensions_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_employees_previous_code ON hr.employees (previous_code);

CREATE UNIQUE INDEX ix_staff_contracts_employee_id_starts_on ON hr.staff_contracts (employee_id, starts_on) WHERE cancelled_at IS NULL;

CREATE UNIQUE INDEX ix_staff_contracts_number ON hr.staff_contracts (number);

CREATE UNIQUE INDEX ix_suspensions_employee_id ON hr.suspensions (employee_id) WHERE ended_on IS NULL AND cancelled_at IS NULL;

CREATE UNIQUE INDEX ix_suspensions_number ON hr.suspensions (number);
