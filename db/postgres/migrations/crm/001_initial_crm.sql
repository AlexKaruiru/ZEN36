-- InitialCrm (crm). Generated from the EF model on 2026-12-21; reviewed by: Claude (new schema, no existing rows)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'crm') THEN
        CREATE SCHEMA crm;
    END IF;
END $EF$;

CREATE TABLE crm.accounts (
    id uuid NOT NULL,
    name character varying(200) NOT NULL,
    industry character varying(50),
    email character varying(254),
    phone character varying(30),
    website character varying(200),
    owner character varying(100),
    customer_code character varying(50),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_accounts PRIMARY KEY (id)
);

CREATE TABLE crm.audit_log (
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

CREATE TABLE crm.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE crm.contacts (
    id uuid NOT NULL,
    account_id uuid,
    full_name character varying(200) NOT NULL,
    job_title character varying(100),
    email character varying(254),
    phone character varying(30),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_contacts PRIMARY KEY (id),
    CONSTRAINT fk_contacts_accounts_account_id FOREIGN KEY (account_id) REFERENCES crm.accounts (id) ON DELETE RESTRICT
);

CREATE TABLE crm.opportunities (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    account_id uuid NOT NULL,
    title character varying(200) NOT NULL,
    amount numeric(19,4) NOT NULL,
    currency_code character varying(3) NOT NULL,
    stage character varying(20) NOT NULL,
    probability integer NOT NULL,
    expected_close date,
    owner character varying(100),
    closed_on date,
    lost_reason character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_opportunities PRIMARY KEY (id),
    CONSTRAINT ck_opportunities_amount CHECK (amount >= 0 AND probability BETWEEN 0 AND 100),
    CONSTRAINT ck_opportunities_closed CHECK ((stage IN ('Won', 'Lost')) = (closed_on IS NOT NULL)),
    CONSTRAINT fk_opportunities_accounts_account_id FOREIGN KEY (account_id) REFERENCES crm.accounts (id) ON DELETE RESTRICT
);

CREATE TABLE crm.tickets (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    account_id uuid,
    contact_id uuid,
    subject character varying(200) NOT NULL,
    description character varying(2000),
    category character varying(50),
    priority character varying(20) NOT NULL,
    status character varying(20) NOT NULL,
    assigned_to character varying(100),
    opened_at timestamp with time zone NOT NULL,
    due_at timestamp with time zone NOT NULL,
    resolved_at timestamp with time zone,
    resolution character varying(1000),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_tickets PRIMARY KEY (id),
    CONSTRAINT ck_tickets_resolved CHECK ((status IN ('Resolved', 'Closed')) = (resolved_at IS NOT NULL AND resolution IS NOT NULL)),
    CONSTRAINT fk_tickets_accounts_account_id FOREIGN KEY (account_id) REFERENCES crm.accounts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_tickets_contacts_contact_id FOREIGN KEY (contact_id) REFERENCES crm.contacts (id) ON DELETE RESTRICT
);

CREATE TABLE crm.leads (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    full_name character varying(200) NOT NULL,
    company character varying(200),
    email character varying(254),
    phone character varying(30),
    source character varying(50),
    owner character varying(100),
    estimated_value numeric(19,4),
    status character varying(20) NOT NULL,
    disqualify_reason character varying(500),
    account_id uuid,
    contact_id uuid,
    opportunity_id uuid,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_leads PRIMARY KEY (id),
    CONSTRAINT ck_leads_converted CHECK ((status = 'Converted') = (account_id IS NOT NULL AND contact_id IS NOT NULL)),
    CONSTRAINT ck_leads_value CHECK (estimated_value IS NULL OR estimated_value >= 0),
    CONSTRAINT fk_leads_accounts_account_id FOREIGN KEY (account_id) REFERENCES crm.accounts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_leads_contacts_contact_id FOREIGN KEY (contact_id) REFERENCES crm.contacts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_leads_opportunities_opportunity_id FOREIGN KEY (opportunity_id) REFERENCES crm.opportunities (id) ON DELETE RESTRICT
);

CREATE TABLE crm.opportunity_stage_changes (
    id uuid NOT NULL,
    opportunity_id uuid NOT NULL,
    from_stage character varying(20) NOT NULL,
    to_stage character varying(20) NOT NULL,
    changed_on date NOT NULL,
    note character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_opportunity_stage_changes PRIMARY KEY (id),
    CONSTRAINT fk_opportunity_stage_changes_opportunities_opportunity_id FOREIGN KEY (opportunity_id) REFERENCES crm.opportunities (id) ON DELETE RESTRICT
);

CREATE TABLE crm.ticket_comments (
    id uuid NOT NULL,
    ticket_id uuid NOT NULL,
    body character varying(2000) NOT NULL,
    is_internal boolean NOT NULL,
    written_at timestamp with time zone NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_ticket_comments PRIMARY KEY (id),
    CONSTRAINT fk_ticket_comments_tickets_ticket_id FOREIGN KEY (ticket_id) REFERENCES crm.tickets (id) ON DELETE RESTRICT
);

CREATE TABLE crm.activities (
    id uuid NOT NULL,
    kind character varying(20) NOT NULL,
    subject character varying(200) NOT NULL,
    notes character varying(2000),
    due_on date,
    assigned_to character varying(100),
    lead_id uuid,
    account_id uuid,
    opportunity_id uuid,
    done_on date,
    outcome character varying(1000),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_activities PRIMARY KEY (id),
    CONSTRAINT ck_activities_one_target CHECK (num_nonnulls(lead_id, account_id, opportunity_id) = 1),
    CONSTRAINT fk_activities_accounts_account_id FOREIGN KEY (account_id) REFERENCES crm.accounts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_activities_leads_lead_id FOREIGN KEY (lead_id) REFERENCES crm.leads (id) ON DELETE RESTRICT,
    CONSTRAINT fk_activities_opportunities_opportunity_id FOREIGN KEY (opportunity_id) REFERENCES crm.opportunities (id) ON DELETE RESTRICT
);

CREATE INDEX ix_accounts_customer_code ON crm.accounts (customer_code);

CREATE UNIQUE INDEX ix_accounts_name ON crm.accounts (name);

CREATE INDEX ix_activities_account_id ON crm.activities (account_id);

CREATE INDEX ix_activities_assigned_to_done_on ON crm.activities (assigned_to, done_on);

CREATE INDEX ix_activities_lead_id ON crm.activities (lead_id);

CREATE INDEX ix_activities_opportunity_id ON crm.activities (opportunity_id);

CREATE INDEX ix_audit_log_changed_at ON crm.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON crm.audit_log (entity_type, entity_id);

CREATE INDEX ix_contacts_account_id ON crm.contacts (account_id);

CREATE INDEX ix_contacts_email ON crm.contacts (email);

CREATE INDEX ix_leads_account_id ON crm.leads (account_id);

CREATE INDEX ix_leads_contact_id ON crm.leads (contact_id);

CREATE UNIQUE INDEX ix_leads_number ON crm.leads (number);

CREATE INDEX ix_leads_opportunity_id ON crm.leads (opportunity_id);

CREATE INDEX ix_leads_status ON crm.leads (status);

CREATE INDEX ix_opportunities_account_id_stage ON crm.opportunities (account_id, stage);

CREATE UNIQUE INDEX ix_opportunities_number ON crm.opportunities (number);

CREATE INDEX ix_opportunity_stage_changes_opportunity_id ON crm.opportunity_stage_changes (opportunity_id);

CREATE INDEX ix_ticket_comments_ticket_id ON crm.ticket_comments (ticket_id);

CREATE INDEX ix_tickets_account_id ON crm.tickets (account_id);

CREATE INDEX ix_tickets_contact_id ON crm.tickets (contact_id);

CREATE UNIQUE INDEX ix_tickets_number ON crm.tickets (number);

CREATE INDEX ix_tickets_status_due_at ON crm.tickets (status, due_at);
