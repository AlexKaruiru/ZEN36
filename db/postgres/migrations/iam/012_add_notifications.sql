-- AddNotifications (iam). Generated from the EF model on 2026-12-28; reviewed by: <name>
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE iam.mail_messages ALTER COLUMN file_name DROP NOT NULL;

ALTER TABLE iam.mail_messages ALTER COLUMN file DROP NOT NULL;

CREATE TABLE iam.notification_cursor (
    id integer NOT NULL,
    read_up_to timestamp with time zone NOT NULL,
    CONSTRAINT pk_notification_cursor PRIMARY KEY (id)
);

CREATE TABLE iam.notification_preferences (
    user_name character varying(100) NOT NULL,
    category character varying(20) NOT NULL,
    delivery character varying(20) NOT NULL,
    CONSTRAINT pk_notification_preferences PRIMARY KEY (user_name, category)
);

CREATE TABLE iam.notifications (
    id uuid NOT NULL,
    user_name character varying(100) NOT NULL,
    key character varying(200) NOT NULL,
    record_key character varying(100),
    category character varying(20) NOT NULL,
    kind character varying(40) NOT NULL,
    record_type character varying(50),
    number character varying(300) NOT NULL,
    name character varying(300),
    actor character varying(100),
    remarks character varying(500),
    due date,
    path character varying(500) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    read_at timestamp with time zone,
    closed_at timestamp with time zone,
    by_mail boolean NOT NULL,
    mailed_at timestamp with time zone,
    CONSTRAINT pk_notifications PRIMARY KEY (id)
);

CREATE INDEX ix_notifications_created_at ON iam.notifications (created_at);

CREATE UNIQUE INDEX ix_notifications_key_user_name ON iam.notifications (key, user_name);

CREATE INDEX ix_notifications_unread ON iam.notifications (user_name) WHERE read_at IS NULL AND closed_at IS NULL;

CREATE INDEX ix_notifications_user_name_created_at ON iam.notifications (user_name, created_at);

CREATE INDEX ix_notifications_user_name_mailed_at ON iam.notifications (user_name, mailed_at) WHERE by_mail;

CREATE INDEX ix_notifications_waiting ON iam.notifications (record_key) WHERE kind = 'waiting' AND closed_at IS NULL;
