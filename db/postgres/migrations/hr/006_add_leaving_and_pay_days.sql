-- AddLeavingAndPayDays (hr). Generated from the EF model on 2026-12-29; reviewed by: Claude (old payslips: no days cut)

DROP INDEX hr.ix_payroll_runs_period;

ALTER TABLE hr.payslips ADD absent_days numeric(7,2) NOT NULL DEFAULT 0.0;

ALTER TABLE hr.payslips ADD full_basic numeric(19,4);

ALTER TABLE hr.payslips ADD not_employed_days numeric(7,2) NOT NULL DEFAULT 0.0;

ALTER TABLE hr.payslips ADD unpaid_leave_days numeric(7,2) NOT NULL DEFAULT 0.0;

ALTER TABLE hr.payslips ADD working_days numeric(7,2) NOT NULL DEFAULT 0.0;

ALTER TABLE hr.payroll_runs ADD departure_id uuid;

ALTER TABLE hr.pay_items ADD by_days_paid boolean NOT NULL DEFAULT FALSE;

ALTER TABLE hr.employees ADD has_given_notice boolean NOT NULL DEFAULT FALSE;

CREATE TABLE hr.clearance_checks (
    id uuid NOT NULL,
    line_no integer NOT NULL,
    area character varying(50) NOT NULL,
    name character varying(150) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_clearance_checks PRIMARY KEY (id)
);

CREATE TABLE hr.departures (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    employee_id uuid NOT NULL,
    employee_code character varying(20) NOT NULL,
    employee_name character varying(200) NOT NULL,
    reason character varying(20) NOT NULL,
    notice_on date NOT NULL,
    last_day date NOT NULL,
    hold_from date,
    note character varying(500),
    cleared_at timestamp with time zone,
    cleared_by character varying(100),
    withdrawn_at timestamp with time zone,
    withdrawn_by character varying(100),
    withdraw_reason character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_departures PRIMARY KEY (id),
    CONSTRAINT ck_departures_dates CHECK (last_day >= notice_on AND (hold_from IS NULL OR (EXTRACT(DAY FROM hold_from) = 1 AND hold_from <= last_day))),
    CONSTRAINT fk_departures_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE RESTRICT
);

CREATE TABLE hr.clearance_items (
    id uuid NOT NULL,
    departure_id uuid NOT NULL,
    line_no integer NOT NULL,
    area character varying(50) NOT NULL,
    name character varying(150) NOT NULL,
    state character varying(20) NOT NULL,
    amount numeric(19,4) NOT NULL,
    note character varying(500),
    decided_by character varying(100),
    decided_at timestamp with time zone,
    CONSTRAINT pk_clearance_items PRIMARY KEY (id),
    CONSTRAINT ck_clearance_items_amount CHECK ((state = 'Charged') = (amount > 0) AND amount >= 0),
    CONSTRAINT fk_clearance_items_departure_departure_id FOREIGN KEY (departure_id) REFERENCES hr.departures (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_payroll_runs_departure_id_period ON hr.payroll_runs (departure_id, period) WHERE status <> 'Rejected' AND departure_id IS NOT NULL;

CREATE UNIQUE INDEX ix_payroll_runs_period ON hr.payroll_runs (period) WHERE status <> 'Rejected' AND departure_id IS NULL;

CREATE UNIQUE INDEX ix_clearance_items_departure_id_line_no ON hr.clearance_items (departure_id, line_no);

CREATE UNIQUE INDEX ix_departures_employee_id ON hr.departures (employee_id) WHERE withdrawn_at IS NULL;

CREATE UNIQUE INDEX ix_departures_number ON hr.departures (number);

ALTER TABLE hr.payroll_runs ADD CONSTRAINT fk_payroll_runs_departures_departure_id FOREIGN KEY (departure_id) REFERENCES hr.departures (id) ON DELETE RESTRICT;
