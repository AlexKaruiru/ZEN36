-- InitialLegal (legal). Generated from the EF model on 2026-12-19; reviewed by: Claude (new legal schema, 9 tables incl. audit_log, no data)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'legal') THEN
        CREATE SCHEMA legal;
    END IF;
END $EF$;

CREATE TABLE legal.audit_log (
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

CREATE TABLE legal.cases (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    title character varying(200) NOT NULL,
    case_type character varying(50),
    forum character varying(200),
    court_reference character varying(100),
    opposing_party character varying(200),
    our_role character varying(20) NOT NULL,
    counsel character varying(200),
    exposure numeric(19,4),
    opened_on date NOT NULL,
    closed_on date,
    outcome character varying(1000),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_cases PRIMARY KEY (id),
    CONSTRAINT ck_cases_dates CHECK (closed_on IS NULL OR closed_on >= opened_on)
);

CREATE TABLE legal.contracts (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    title character varying(200) NOT NULL,
    counterparty character varying(200) NOT NULL,
    contract_type character varying(50),
    owner character varying(100),
    value numeric(19,4),
    currency_code character varying(3),
    start_date date NOT NULL,
    end_date date,
    notice_days integer NOT NULL,
    auto_renew boolean NOT NULL,
    renewal_term_months integer,
    terminated_on date,
    termination_reason character varying(1000),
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
    CONSTRAINT pk_contracts PRIMARY KEY (id),
    CONSTRAINT ck_contracts_dates CHECK (end_date IS NULL OR end_date >= start_date),
    CONSTRAINT ck_contracts_terms CHECK (notice_days BETWEEN 0 AND 3650 AND (value IS NULL OR value >= 0) AND (NOT auto_renew OR (end_date IS NOT NULL AND renewal_term_months BETWEEN 1 AND 120)))
);

CREATE TABLE legal.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE legal.obligations (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    title character varying(200) NOT NULL,
    authority character varying(200),
    owner character varying(100),
    frequency character varying(20) NOT NULL,
    next_due_date date,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_obligations PRIMARY KEY (id)
);

CREATE TABLE legal.case_events (
    id uuid NOT NULL,
    case_id uuid NOT NULL,
    event_date date NOT NULL,
    description character varying(1000) NOT NULL,
    next_action_on date,
    next_action character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_case_events PRIMARY KEY (id),
    CONSTRAINT fk_case_events_cases_case_id FOREIGN KEY (case_id) REFERENCES legal.cases (id) ON DELETE RESTRICT
);

CREATE TABLE legal.contract_renewals (
    id uuid NOT NULL,
    contract_id uuid NOT NULL,
    previous_end_date date NOT NULL,
    new_end_date date NOT NULL,
    note character varying(1000),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_contract_renewals PRIMARY KEY (id),
    CONSTRAINT ck_contract_renewals_dates CHECK (new_end_date > previous_end_date),
    CONSTRAINT fk_contract_renewals_contracts_contract_id FOREIGN KEY (contract_id) REFERENCES legal.contracts (id) ON DELETE RESTRICT
);

CREATE TABLE legal.legal_fees (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    case_id uuid,
    contract_id uuid,
    supplier_code character varying(20) NOT NULL,
    supplier_invoice_number character varying(50) NOT NULL,
    invoice_date date NOT NULL,
    description character varying(200) NOT NULL,
    amount numeric(19,4) NOT NULL,
    expense_account_code character varying(20) NOT NULL,
    tax_code character varying(20),
    bill_id uuid NOT NULL,
    bill_number character varying(20) NOT NULL,
    gross_total numeric(19,4) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_legal_fees PRIMARY KEY (id),
    CONSTRAINT ck_legal_fees_amount CHECK (amount > 0),
    CONSTRAINT ck_legal_fees_target CHECK ((case_id IS NULL) <> (contract_id IS NULL)),
    CONSTRAINT fk_legal_fees_cases_case_id FOREIGN KEY (case_id) REFERENCES legal.cases (id) ON DELETE RESTRICT,
    CONSTRAINT fk_legal_fees_contracts_contract_id FOREIGN KEY (contract_id) REFERENCES legal.contracts (id) ON DELETE RESTRICT
);

CREATE TABLE legal.obligation_completions (
    id uuid NOT NULL,
    obligation_id uuid NOT NULL,
    due_date date NOT NULL,
    completed_on date NOT NULL,
    note character varying(1000),
    evidence_reference character varying(100),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_obligation_completions PRIMARY KEY (id),
    CONSTRAINT fk_obligation_completions_obligations_obligation_id FOREIGN KEY (obligation_id) REFERENCES legal.obligations (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON legal.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON legal.audit_log (entity_type, entity_id);

CREATE INDEX ix_case_events_case_id ON legal.case_events (case_id);

CREATE INDEX ix_case_events_next_action_on ON legal.case_events (next_action_on);

CREATE UNIQUE INDEX ix_cases_number ON legal.cases (number);

CREATE INDEX ix_contract_renewals_contract_id ON legal.contract_renewals (contract_id);

CREATE INDEX ix_contracts_end_date ON legal.contracts (end_date);

CREATE UNIQUE INDEX ix_contracts_number ON legal.contracts (number);

CREATE UNIQUE INDEX ix_legal_fees_bill_id ON legal.legal_fees (bill_id);

CREATE INDEX ix_legal_fees_case_id ON legal.legal_fees (case_id);

CREATE INDEX ix_legal_fees_contract_id ON legal.legal_fees (contract_id);

CREATE UNIQUE INDEX ix_legal_fees_number ON legal.legal_fees (number);

CREATE UNIQUE INDEX ix_legal_fees_supplier_code_supplier_invoice_number ON legal.legal_fees (supplier_code, supplier_invoice_number);

CREATE UNIQUE INDEX ix_obligation_completions_obligation_id_due_date ON legal.obligation_completions (obligation_id, due_date);

CREATE INDEX ix_obligations_next_due_date ON legal.obligations (next_due_date);

CREATE UNIQUE INDEX ix_obligations_number ON legal.obligations (number);
