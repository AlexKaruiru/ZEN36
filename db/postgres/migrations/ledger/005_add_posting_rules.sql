-- AddPostingRules (ledger). Generated from the EF model on 2026-12-16; reviewed by: Claude (2 new tables, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.posting_rules (
    id uuid NOT NULL,
    code character varying(50) NOT NULL,
    description character varying(200) NOT NULL,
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
    CONSTRAINT pk_posting_rules PRIMARY KEY (id)
);

CREATE TABLE ledger.posting_rule_lines (
    id uuid NOT NULL,
    posting_rule_id uuid NOT NULL,
    line_no integer NOT NULL,
    side character varying(10) NOT NULL,
    account_code character varying(20) NOT NULL,
    amount_key character varying(30) NOT NULL,
    memo character varying(200),
    CONSTRAINT pk_posting_rule_lines PRIMARY KEY (id),
    CONSTRAINT fk_posting_rule_lines_posting_rules_posting_rule_id FOREIGN KEY (posting_rule_id) REFERENCES ledger.posting_rules (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX ix_posting_rule_lines_posting_rule_id_line_no ON ledger.posting_rule_lines (posting_rule_id, line_no);

CREATE UNIQUE INDEX ix_posting_rules_code ON ledger.posting_rules (code);
