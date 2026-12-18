-- AddBudgets (ledger). Generated from the EF model on 2026-12-18; reviewed by: Claude (2 new tables, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.budgets (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    start_month date NOT NULL,
    months integer NOT NULL,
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
    CONSTRAINT pk_budgets PRIMARY KEY (id),
    CONSTRAINT ck_budgets_period CHECK (months BETWEEN 1 AND 24 AND EXTRACT(DAY FROM start_month) = 1)
);

CREATE TABLE ledger.budget_lines (
    id uuid NOT NULL,
    budget_id uuid NOT NULL,
    account_code character varying(20) NOT NULL,
    month_index integer NOT NULL,
    amount numeric(19,4) NOT NULL,
    CONSTRAINT pk_budget_lines PRIMARY KEY (id),
    CONSTRAINT ck_budget_lines_values CHECK (month_index BETWEEN 0 AND 23 AND amount >= 0),
    CONSTRAINT fk_budget_lines_budgets_budget_id FOREIGN KEY (budget_id) REFERENCES ledger.budgets (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX ix_budget_lines_budget_id_account_code_month_index ON ledger.budget_lines (budget_id, account_code, month_index);

CREATE UNIQUE INDEX ix_budgets_code ON ledger.budgets (code);
