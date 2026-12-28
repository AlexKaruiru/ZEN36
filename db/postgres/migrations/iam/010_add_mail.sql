-- AddMail (iam). Generated from the EF model on 2026-12-28; reviewed by: Claude (new column and table only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE iam.company_details ADD payment_details character varying(500);

CREATE TABLE iam.mail_messages (
    id uuid NOT NULL,
    recipients character varying(1000) NOT NULL,
    reply_to character varying(200),
    subject character varying(200) NOT NULL,
    body character varying(5000) NOT NULL,
    reference character varying(100),
    file_name character varying(150) NOT NULL,
    file bytea NOT NULL,
    status character varying(20) NOT NULL,
    attempts integer NOT NULL,
    next_attempt_at timestamp with time zone NOT NULL,
    last_error character varying(500),
    sent_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_mail_messages PRIMARY KEY (id)
);

CREATE INDEX ix_mail_messages_created_at ON iam.mail_messages (created_at);

CREATE INDEX ix_mail_messages_reference ON iam.mail_messages (reference);

CREATE INDEX ix_mail_messages_waiting ON iam.mail_messages (next_attempt_at) WHERE status = 'Queued';
