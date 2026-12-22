-- InitialTax (tax). Generated from the EF model on 2026-12-22; reviewed by: Claude (new schema; obligation code is the alternate key returns point at)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'tax') THEN
        CREATE SCHEMA tax;
    END IF;
END $EF$;

CREATE TABLE tax.audit_log (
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

CREATE TABLE tax.etims_documents (
    id uuid NOT NULL,
    document_number character varying(30) NOT NULL,
    date date NOT NULL,
    customer_name character varying(200) NOT NULL,
    customer_pin character varying(20),
    net numeric(19,2) NOT NULL,
    tax numeric(19,2) NOT NULL,
    status integer NOT NULL,
    attempts integer NOT NULL,
    last_error character varying(500),
    control_number character varying(100),
    signature character varying(500),
    sent_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_etims_documents PRIMARY KEY (id)
);

CREATE TABLE tax.obligations (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    kind integer NOT NULL,
    due_day integer NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_obligations PRIMARY KEY (id),
    CONSTRAINT ak_obligations_code UNIQUE (code),
    CONSTRAINT ck_obligations_due_day CHECK (due_day BETWEEN 1 AND 28)
);

CREATE TABLE tax.withholding_certificates (
    id uuid NOT NULL,
    direction integer NOT NULL,
    kind integer NOT NULL,
    certificate_no character varying(50) NOT NULL,
    date date NOT NULL,
    party_pin character varying(20) NOT NULL,
    party_name character varying(200) NOT NULL,
    invoice_number character varying(50),
    gross_amount numeric(19,2) NOT NULL,
    tax_withheld numeric(19,2) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_withholding_certificates PRIMARY KEY (id),
    CONSTRAINT ck_withholding_certificates_amounts CHECK (gross_amount > 0 AND tax_withheld > 0 AND tax_withheld <= gross_amount)
);

CREATE TABLE tax.returns (
    id uuid NOT NULL,
    obligation_code character varying(20) NOT NULL,
    year integer NOT NULL,
    month integer NOT NULL,
    status integer NOT NULL,
    taxable_sales numeric(19,2) NOT NULL,
    zero_rated_sales numeric(19,2) NOT NULL,
    exempt_sales numeric(19,2) NOT NULL,
    output_tax numeric(19,2) NOT NULL,
    taxable_purchases numeric(19,2) NOT NULL,
    input_tax numeric(19,2) NOT NULL,
    withholding_credits numeric(19,2) NOT NULL,
    credit_brought_forward numeric(19,2) NOT NULL,
    payable numeric(19,2) NOT NULL,
    credit_carried_forward numeric(19,2) NOT NULL,
    acknowledgement_no character varying(50),
    filed_at timestamp with time zone,
    filed_by character varying(100),
    payment_reference character varying(50),
    paid_on date,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_returns PRIMARY KEY (id),
    CONSTRAINT ck_returns_period CHECK (month BETWEEN 1 AND 12 AND payable >= 0 AND credit_carried_forward >= 0),
    CONSTRAINT fk_returns_obligations_obligation_code FOREIGN KEY (obligation_code) REFERENCES tax.obligations (code) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON tax.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON tax.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_etims_documents_document_number ON tax.etims_documents (document_number);

CREATE INDEX ix_etims_documents_status_date ON tax.etims_documents (status, date);

CREATE UNIQUE INDEX ix_obligations_code ON tax.obligations (code);

CREATE UNIQUE INDEX ix_returns_obligation_code_year_month ON tax.returns (obligation_code, year, month);

CREATE INDEX ix_withholding_certificates_date ON tax.withholding_certificates (date);

CREATE UNIQUE INDEX ix_withholding_certificates_direction_certificate_no ON tax.withholding_certificates (direction, certificate_no);
