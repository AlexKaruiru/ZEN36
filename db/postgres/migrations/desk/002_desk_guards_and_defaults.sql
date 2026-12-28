-- Staff tickets (desk): guards and the first settings. Hand-written; reviewed by: Claude (new tables only).

-- 1) What happened on a ticket is kept as it was, also when the ticket itself is deleted (that only hides it).
CREATE OR REPLACE FUNCTION desk.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on desk.% is not allowed: the history of tickets is kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

CREATE TRIGGER trg_ticket_events_no_change BEFORE UPDATE OR DELETE ON desk.ticket_events FOR EACH ROW EXECUTE FUNCTION desk.fn_block_change();
CREATE TRIGGER trg_tickets_no_delete BEFORE DELETE ON desk.tickets FOR EACH ROW EXECUTE FUNCTION desk.fn_block_change();

-- 2) What each severity means and allows, in working hours. Changed on the setup screen.
INSERT INTO desk.severity_levels (id, severity, meaning, answer_hours, resolve_hours, created_by, created_at) VALUES
    (gen_random_uuid(), 'Critical', 'Work has stopped for many people, or money or data is at risk.', 1, 4, 'system:setup', now()),
    (gen_random_uuid(), 'High', 'One person cannot work, or a deadline is in danger.', 2, 9, 'system:setup', now()),
    (gen_random_uuid(), 'Normal', 'Work goes on, but something needs doing.', 4, 27, 'system:setup', now()),
    (gen_random_uuid(), 'Low', 'A question, or something that can wait.', 9, 45, 'system:setup', now());

-- 3) Monday to Friday, 08:00 to 17:00.
INSERT INTO desk.working_days (id, day, from_time, to_time, created_by, created_at)
SELECT gen_random_uuid(), d, CASE WHEN d IN ('Saturday', 'Sunday') THEN NULL ELSE time '08:00' END, CASE WHEN d IN ('Saturday', 'Sunday') THEN NULL ELSE time '17:00' END, 'system:setup', now()
FROM unnest(ARRAY['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']) AS d;
