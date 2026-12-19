-- InitialHr (hr). Generated from the EF model on 2026-12-19; reviewed by: Claude (new hr schema, 10 tables incl. audit_log, no data)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'hr') THEN
        CREATE SCHEMA hr;
    END IF;
END $EF$;

CREATE TABLE hr.audit_log (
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

CREATE TABLE hr.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE hr.employees (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    department character varying(100),
    job_title character varying(100),
    hire_date date NOT NULL,
    exit_date date,
    basic_salary numeric(19,4) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_employees PRIMARY KEY (id),
    CONSTRAINT ck_employees_values CHECK (basic_salary >= 0 AND (exit_date IS NULL OR exit_date >= hire_date))
);

CREATE TABLE hr.pay_items (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    kind character varying(20) NOT NULL,
    method character varying(20) NOT NULL,
    basis character varying(20) NOT NULL,
    taxable boolean NOT NULL,
    reduces_taxable boolean NOT NULL,
    applies_to_all boolean NOT NULL,
    sequence integer NOT NULL,
    expense_account_code character varying(20),
    liability_account_code character varying(20),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_pay_items PRIMARY KEY (id)
);

CREATE TABLE hr.payroll_runs (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    period date NOT NULL,
    pay_date date NOT NULL,
    gross_total numeric(19,4) NOT NULL,
    deductions_total numeric(19,4) NOT NULL,
    employer_cost_total numeric(19,4) NOT NULL,
    net_total numeric(19,4) NOT NULL,
    journal_id uuid,
    posting_error character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_payroll_runs PRIMARY KEY (id),
    CONSTRAINT ck_payroll_runs_dates CHECK (EXTRACT(DAY FROM period) = 1 AND pay_date >= period)
);

CREATE TABLE hr.employee_pay_items (
    id uuid NOT NULL,
    employee_id uuid NOT NULL,
    pay_item_code character varying(20) NOT NULL,
    amount numeric(19,4),
    CONSTRAINT pk_employee_pay_items PRIMARY KEY (id),
    CONSTRAINT fk_employee_pay_items_employees_employee_id FOREIGN KEY (employee_id) REFERENCES hr.employees (id) ON DELETE CASCADE
);

CREATE TABLE hr.pay_item_rates (
    id uuid NOT NULL,
    pay_item_id uuid NOT NULL,
    effective_from date NOT NULL,
    rate numeric(9,4),
    cap numeric(19,4),
    relief numeric(19,4),
    CONSTRAINT pk_pay_item_rates PRIMARY KEY (id),
    CONSTRAINT ck_pay_item_rates_values CHECK ((rate IS NULL OR rate BETWEEN 0 AND 100) AND (cap IS NULL OR cap >= 0) AND (relief IS NULL OR relief >= 0)),
    CONSTRAINT fk_pay_item_rates_pay_items_pay_item_id FOREIGN KEY (pay_item_id) REFERENCES hr.pay_items (id) ON DELETE CASCADE
);

CREATE TABLE hr.payslips (
    id uuid NOT NULL,
    run_id uuid NOT NULL,
    employee_id uuid NOT NULL,
    employee_code character varying(20) NOT NULL,
    employee_name character varying(200) NOT NULL,
    basic numeric(19,4) NOT NULL,
    gross numeric(19,4) NOT NULL,
    taxable numeric(19,4) NOT NULL,
    deductions numeric(19,4) NOT NULL,
    employer_cost numeric(19,4) NOT NULL,
    net numeric(19,4) NOT NULL,
    CONSTRAINT pk_payslips PRIMARY KEY (id),
    CONSTRAINT ck_payslips_net CHECK (net = gross - deductions AND net >= 0),
    CONSTRAINT fk_payslips_payroll_runs_run_id FOREIGN KEY (run_id) REFERENCES hr.payroll_runs (id) ON DELETE CASCADE
);

CREATE TABLE hr.pay_item_bands (
    id uuid NOT NULL,
    rate_id uuid NOT NULL,
    line_no integer NOT NULL,
    from_amount numeric(19,4) NOT NULL,
    rate numeric(9,4) NOT NULL,
    CONSTRAINT pk_pay_item_bands PRIMARY KEY (id),
    CONSTRAINT ck_pay_item_bands_values CHECK (from_amount >= 0 AND rate BETWEEN 0 AND 100),
    CONSTRAINT fk_pay_item_bands_pay_item_rates_rate_id FOREIGN KEY (rate_id) REFERENCES hr.pay_item_rates (id) ON DELETE CASCADE
);

CREATE TABLE hr.payslip_lines (
    id uuid NOT NULL,
    payslip_id uuid NOT NULL,
    line_no integer NOT NULL,
    pay_item_code character varying(20) NOT NULL,
    pay_item_name character varying(200) NOT NULL,
    kind character varying(20) NOT NULL,
    amount numeric(19,4) NOT NULL,
    expense_account_code character varying(20),
    liability_account_code character varying(20),
    CONSTRAINT pk_payslip_lines PRIMARY KEY (id),
    CONSTRAINT ck_payslip_lines_amount CHECK (amount >= 0),
    CONSTRAINT fk_payslip_lines_payslips_payslip_id FOREIGN KEY (payslip_id) REFERENCES hr.payslips (id) ON DELETE CASCADE
);

CREATE INDEX ix_audit_log_changed_at ON hr.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON hr.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_employee_pay_items_employee_id_pay_item_code ON hr.employee_pay_items (employee_id, pay_item_code);

CREATE UNIQUE INDEX ix_employees_code ON hr.employees (code);

CREATE UNIQUE INDEX ix_pay_item_bands_rate_id_line_no ON hr.pay_item_bands (rate_id, line_no);

CREATE UNIQUE INDEX ix_pay_item_rates_pay_item_id_effective_from ON hr.pay_item_rates (pay_item_id, effective_from);

CREATE UNIQUE INDEX ix_pay_items_code ON hr.pay_items (code);

CREATE UNIQUE INDEX ix_payroll_runs_number ON hr.payroll_runs (number);

CREATE UNIQUE INDEX ix_payroll_runs_period ON hr.payroll_runs (period) WHERE status <> 'Rejected';

CREATE UNIQUE INDEX ix_payslip_lines_payslip_id_line_no ON hr.payslip_lines (payslip_id, line_no);

CREATE INDEX ix_payslips_employee_id ON hr.payslips (employee_id);

CREATE UNIQUE INDEX ix_payslips_run_id_employee_id ON hr.payslips (run_id, employee_id);
