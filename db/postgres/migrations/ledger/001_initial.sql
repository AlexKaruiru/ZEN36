-- Ledger (fin): chart of accounts, journals, audit log, journal number counter.

CREATE TABLE ledger.accounts (
    id           uuid                     NOT NULL,
    code         varchar(20)              NOT NULL,
    name         varchar(200)             NOT NULL,
    type         varchar(20)              NOT NULL,
    is_active    boolean                  NOT NULL,
    created_by   varchar(100)             NOT NULL,
    created_at   timestamptz              NOT NULL,
    modified_by  varchar(100),
    modified_at  timestamptz,
    CONSTRAINT pk_accounts PRIMARY KEY (id)
);
CREATE UNIQUE INDEX ix_accounts_code ON ledger.accounts (code);

CREATE TABLE ledger.journal_entries (
    id                      uuid          NOT NULL,
    number                  bigint        NOT NULL,
    entry_date              date          NOT NULL,
    reference               varchar(50),
    description             varchar(500)  NOT NULL,
    status                  varchar(20)   NOT NULL,
    reverses_journal_id     uuid,
    reversed_by_journal_id  uuid,
    source_module           varchar(20)   NOT NULL,
    created_by              varchar(100)  NOT NULL,
    created_at              timestamptz   NOT NULL,
    modified_by             varchar(100),
    modified_at             timestamptz,
    CONSTRAINT pk_journal_entries PRIMARY KEY (id)
);
CREATE UNIQUE INDEX ix_journal_entries_number ON ledger.journal_entries (number);
CREATE INDEX ix_journal_entries_entry_date ON ledger.journal_entries (entry_date);

CREATE TABLE ledger.journal_lines (
    id                uuid           NOT NULL,
    journal_entry_id  uuid           NOT NULL,
    line_no           integer        NOT NULL,
    account_id        uuid           NOT NULL,
    account_code      varchar(20)    NOT NULL,
    debit             numeric(19,4)  NOT NULL,
    credit            numeric(19,4)  NOT NULL,
    memo              varchar(500),
    CONSTRAINT pk_journal_lines PRIMARY KEY (id),
    CONSTRAINT ck_journal_lines_one_side CHECK ((debit > 0 AND credit = 0) OR (credit > 0 AND debit = 0)),
    CONSTRAINT fk_journal_lines_accounts_account_id FOREIGN KEY (account_id) REFERENCES ledger.accounts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_journal_lines_journal_entries_journal_entry_id FOREIGN KEY (journal_entry_id) REFERENCES ledger.journal_entries (id) ON DELETE RESTRICT
);
CREATE INDEX ix_journal_lines_account_id ON ledger.journal_lines (account_id);
CREATE UNIQUE INDEX ix_journal_lines_journal_entry_id_line_no ON ledger.journal_lines (journal_entry_id, line_no);

-- Single-row counter for gap-free journal numbers (row-locked by UPDATE ... RETURNING inside the posting transaction).
CREATE TABLE ledger.journal_counters (
    id           integer  NOT NULL,
    last_number  bigint   NOT NULL,
    CONSTRAINT pk_journal_counters PRIMARY KEY (id)
);
INSERT INTO ledger.journal_counters (id, last_number) VALUES (1, 0);

-- Every change to an audited ledger record: who, when, old and new values (written by the app in the same transaction).
CREATE TABLE ledger.audit_log (
    id           uuid          NOT NULL,
    entity_type  varchar(100)  NOT NULL,
    entity_id    uuid          NOT NULL,
    action       varchar(20)   NOT NULL,
    changed_by   varchar(100)  NOT NULL,
    changed_at   timestamptz   NOT NULL,
    old_values   jsonb,
    new_values   jsonb,
    trace_id     varchar(64),
    CONSTRAINT pk_audit_log PRIMARY KEY (id)
);
CREATE INDEX ix_audit_log_entity_type_entity_id ON ledger.audit_log (entity_type, entity_id);
CREATE INDEX ix_audit_log_changed_at ON ledger.audit_log (changed_at);
