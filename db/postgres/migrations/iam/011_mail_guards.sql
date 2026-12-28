-- Mail guards (iam). Hand-written; reviewed by: Claude (triggers only, no data change).

-- What was sent, to whom and by whom stays as it was. Only the outcome of sending changes, and not any more once it is sent.
CREATE OR REPLACE FUNCTION iam.fn_mail_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status = 'Sent' THEN
        RAISE EXCEPTION 'Message % is sent and cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    IF (NEW.recipients, NEW.subject, NEW.body, NEW.file_name, NEW.file, NEW.created_by, NEW.created_at)
        IS DISTINCT FROM (OLD.recipients, OLD.subject, OLD.body, OLD.file_name, OLD.file, OLD.created_by, OLD.created_at) THEN
        RAISE EXCEPTION 'The content of message % cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_mail_messages_rules BEFORE UPDATE ON iam.mail_messages FOR EACH ROW EXECUTE FUNCTION iam.fn_mail_rules();
CREATE TRIGGER trg_mail_messages_no_delete BEFORE DELETE ON iam.mail_messages FOR EACH ROW EXECUTE FUNCTION iam.fn_block_change();
