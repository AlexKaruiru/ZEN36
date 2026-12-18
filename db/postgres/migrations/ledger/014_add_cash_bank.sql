-- AddCashBank (ledger). Generated from the EF model on 2026-12-18; reviewed by: Claude (3 new tables, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.bank_accounts (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    bank_name character varying(100),
    account_number_last4 character varying(4),
    currency_code character varying(3) NOT NULL,
    gl_account_code character varying(20) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_bank_accounts PRIMARY KEY (id),
    CONSTRAINT ck_bank_accounts_last4 CHECK (account_number_last4 IS NULL OR account_number_last4 ~ '^[0-9]{4}$'),
    CONSTRAINT fk_bank_accounts_currencies_currency_code FOREIGN KEY (currency_code) REFERENCES ledger.currencies (code) ON DELETE RESTRICT
);

CREATE TABLE ledger.bank_entries (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    bank_account_id uuid NOT NULL,
    bank_account_code character varying(20) NOT NULL,
    kind character varying(10) NOT NULL,
    entry_date date NOT NULL,
    amount numeric(19,4) NOT NULL,
    counter_account_code character varying(20) NOT NULL,
    to_bank_account_code character varying(20),
    description character varying(200) NOT NULL,
    reference character varying(50),
    journal_id uuid,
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
    CONSTRAINT pk_bank_entries PRIMARY KEY (id),
    CONSTRAINT ck_bank_entries_amount CHECK (amount > 0),
    CONSTRAINT ck_bank_entries_kind CHECK (kind IN ('Receipt','Payment','Transfer') AND (kind = 'Transfer') = (to_bank_account_code IS NOT NULL)),
    CONSTRAINT fk_bank_entries_bank_accounts_bank_account_id FOREIGN KEY (bank_account_id) REFERENCES ledger.bank_accounts (id) ON DELETE RESTRICT
);

CREATE TABLE ledger.bank_statement_lines (
    id uuid NOT NULL,
    bank_account_id uuid NOT NULL,
    line_date date NOT NULL,
    description character varying(200) NOT NULL,
    reference character varying(50),
    amount numeric(19,4) NOT NULL,
    matched_journal_line_id uuid,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_bank_statement_lines PRIMARY KEY (id),
    CONSTRAINT ck_bank_statement_lines_amount CHECK (amount <> 0),
    CONSTRAINT fk_bank_statement_lines_bank_accounts_bank_account_id FOREIGN KEY (bank_account_id) REFERENCES ledger.bank_accounts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_bank_statement_lines_journal_line_matched_journal_line_id FOREIGN KEY (matched_journal_line_id) REFERENCES ledger.journal_lines (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_bank_accounts_code ON ledger.bank_accounts (code);

CREATE INDEX ix_bank_accounts_currency_code ON ledger.bank_accounts (currency_code);

CREATE UNIQUE INDEX ix_bank_accounts_gl_account_code ON ledger.bank_accounts (gl_account_code);

CREATE INDEX ix_bank_entries_bank_account_id_entry_date ON ledger.bank_entries (bank_account_id, entry_date);

CREATE UNIQUE INDEX ix_bank_entries_number ON ledger.bank_entries (number);

CREATE INDEX ix_bank_statement_lines_bank_account_id_line_date ON ledger.bank_statement_lines (bank_account_id, line_date);

CREATE UNIQUE INDEX ix_bank_statement_lines_matched_journal_line_id ON ledger.bank_statement_lines (matched_journal_line_id) WHERE matched_journal_line_id IS NOT NULL;
