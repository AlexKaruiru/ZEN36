-- InitialProjects (prj). Generated from the EF model on 2026-12-22; reviewed by: Claude (new schema; source_key unique where set so module-sent costs are recorded once)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'prj') THEN
        CREATE SCHEMA prj;
    END IF;
END $EF$;

CREATE TABLE prj.audit_log (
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

CREATE TABLE prj.projects (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    manager character varying(100) NOT NULL,
    customer_code character varying(30),
    branch character varying(50),
    billing integer NOT NULL,
    contract_value numeric(19,2) NOT NULL,
    income_account_code character varying(20),
    tax_code character varying(10),
    start_date date NOT NULL,
    end_date date,
    status integer NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_projects PRIMARY KEY (id),
    CONSTRAINT ck_projects_contract CHECK (contract_value >= 0 AND (end_date IS NULL OR end_date >= start_date))
);

CREATE TABLE prj.invoices (
    id uuid NOT NULL,
    project_id uuid NOT NULL,
    sequence integer NOT NULL,
    reference character varying(40) NOT NULL,
    kind integer NOT NULL,
    invoice_number character varying(30) NOT NULL,
    amount numeric(19,2) NOT NULL,
    invoice_date date NOT NULL,
    up_to date,
    CONSTRAINT pk_invoices PRIMARY KEY (id),
    CONSTRAINT ck_invoices_amount CHECK (amount > 0),
    CONSTRAINT fk_invoices_projects_project_id FOREIGN KEY (project_id) REFERENCES prj.projects (id) ON DELETE RESTRICT
);

CREATE TABLE prj.members (
    id uuid NOT NULL,
    project_id uuid NOT NULL,
    user_name character varying(100) NOT NULL,
    role character varying(100),
    cost_rate numeric(19,2) NOT NULL,
    bill_rate numeric(19,2) NOT NULL,
    CONSTRAINT pk_members PRIMARY KEY (id),
    CONSTRAINT ck_members_rates CHECK (cost_rate >= 0 AND bill_rate >= 0),
    CONSTRAINT fk_members_projects_project_id FOREIGN KEY (project_id) REFERENCES prj.projects (id) ON DELETE CASCADE
);

CREATE TABLE prj.milestones (
    id uuid NOT NULL,
    project_id uuid NOT NULL,
    sequence integer NOT NULL,
    name character varying(200) NOT NULL,
    due_date date NOT NULL,
    amount numeric(19,2) NOT NULL,
    status integer NOT NULL,
    reached_on date,
    invoice_number character varying(30),
    CONSTRAINT pk_milestones PRIMARY KEY (id),
    CONSTRAINT ck_milestones_amount CHECK (amount > 0),
    CONSTRAINT fk_milestones_project_project_id FOREIGN KEY (project_id) REFERENCES prj.projects (id) ON DELETE RESTRICT
);

CREATE TABLE prj.tasks (
    id uuid NOT NULL,
    project_id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    budget_hours numeric(9,2) NOT NULL,
    budget_cost numeric(19,2) NOT NULL,
    is_closed boolean NOT NULL,
    CONSTRAINT pk_tasks PRIMARY KEY (id),
    CONSTRAINT ck_tasks_budget CHECK (budget_hours >= 0 AND budget_cost >= 0),
    CONSTRAINT fk_tasks_projects_project_id FOREIGN KEY (project_id) REFERENCES prj.projects (id) ON DELETE RESTRICT
);

CREATE TABLE prj.costs (
    id uuid NOT NULL,
    project_id uuid NOT NULL,
    task_id uuid NOT NULL,
    cost_date date NOT NULL,
    type integer NOT NULL,
    description character varying(300) NOT NULL,
    amount numeric(19,2) NOT NULL,
    billable boolean NOT NULL,
    bill_amount numeric(19,2) NOT NULL,
    source integer NOT NULL,
    source_key character varying(100),
    invoice_number character varying(30),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_costs PRIMARY KEY (id),
    CONSTRAINT ck_costs_bill CHECK (amount <> 0 AND (billable OR bill_amount = 0)),
    CONSTRAINT fk_costs_project_task_task_id FOREIGN KEY (task_id) REFERENCES prj.tasks (id) ON DELETE RESTRICT,
    CONSTRAINT fk_costs_projects_project_id FOREIGN KEY (project_id) REFERENCES prj.projects (id) ON DELETE RESTRICT
);

CREATE TABLE prj.time_entries (
    id uuid NOT NULL,
    project_id uuid NOT NULL,
    task_id uuid NOT NULL,
    person character varying(100) NOT NULL,
    work_date date NOT NULL,
    hours numeric(5,2) NOT NULL,
    description character varying(500) NOT NULL,
    billable boolean NOT NULL,
    cost_rate numeric(19,2) NOT NULL,
    bill_rate numeric(19,2) NOT NULL,
    status integer NOT NULL,
    approved_by character varying(100),
    reject_reason character varying(300),
    invoice_number character varying(30),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_time_entries PRIMARY KEY (id),
    CONSTRAINT ck_time_entries_hours CHECK (hours > 0 AND hours <= 24 AND cost_rate >= 0 AND bill_rate >= 0),
    CONSTRAINT fk_time_entries_projects_project_id FOREIGN KEY (project_id) REFERENCES prj.projects (id) ON DELETE RESTRICT,
    CONSTRAINT fk_time_entries_tasks_task_id FOREIGN KEY (task_id) REFERENCES prj.tasks (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON prj.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON prj.audit_log (entity_type, entity_id);

CREATE INDEX ix_costs_project_id_cost_date ON prj.costs (project_id, cost_date);

CREATE UNIQUE INDEX ix_costs_source_key ON prj.costs (source_key) WHERE source_key IS NOT NULL;

CREATE INDEX ix_costs_task_id ON prj.costs (task_id);

CREATE UNIQUE INDEX ix_invoices_project_id_sequence ON prj.invoices (project_id, sequence);

CREATE UNIQUE INDEX ix_invoices_reference ON prj.invoices (reference);

CREATE UNIQUE INDEX ix_members_project_id_user_name ON prj.members (project_id, user_name);

CREATE UNIQUE INDEX ix_milestones_project_id_sequence ON prj.milestones (project_id, sequence);

CREATE UNIQUE INDEX ix_projects_code ON prj.projects (code);

CREATE INDEX ix_projects_manager ON prj.projects (manager);

CREATE UNIQUE INDEX ix_tasks_project_id_code ON prj.tasks (project_id, code);

CREATE INDEX ix_time_entries_person_work_date ON prj.time_entries (person, work_date);

CREATE INDEX ix_time_entries_project_id_status ON prj.time_entries (project_id, status);

CREATE INDEX ix_time_entries_task_id ON prj.time_entries (task_id);
