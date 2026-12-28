-- AddTicketStages (desk). Generated from the EF model on 2026-12-28; reviewed by: Claude (order changed: the stages first, then every ticket gets its own).

CREATE TABLE desk.stages (
    id uuid NOT NULL,
    name character varying(60) NOT NULL,
    kind character varying(20) NOT NULL,
    position integer NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_stages PRIMARY KEY (id)
);

-- Changed on the setup screen; the kind is what a stage means.
INSERT INTO desk.stages (id, name, kind, position, is_active, created_by, created_at) VALUES
    (gen_random_uuid(), 'New', 'New', 1, true, 'system:setup', now()),
    (gen_random_uuid(), 'Assigned', 'Assigned', 2, true, 'system:setup', now()),
    (gen_random_uuid(), 'In progress', 'InProgress', 3, true, 'system:setup', now()),
    (gen_random_uuid(), 'Reopened', 'Reopened', 4, true, 'system:setup', now()),
    (gen_random_uuid(), 'Resolved', 'Solved', 5, true, 'system:setup', now()),
    (gen_random_uuid(), 'Support testing', 'Testing', 6, true, 'system:setup', now()),
    (gen_random_uuid(), 'QA testing', 'Testing', 7, true, 'system:setup', now()),
    (gen_random_uuid(), 'Closed', 'Closed', 8, true, 'system:setup', now());

ALTER TABLE desk.tickets ADD stage_id uuid;

ALTER TABLE desk.tickets ADD stage_since timestamp with time zone;

UPDATE desk.tickets t SET
    stage_since = coalesce(t.resolved_at, t.opened_at),
    stage_id = s.id
FROM desk.stages s
WHERE s.kind = CASE t.status
    WHEN 'Open' THEN CASE WHEN t.assigned_to IS NULL THEN 'New' ELSE 'Assigned' END
    WHEN 'InProgress' THEN CASE WHEN t.reopen_count > 0 THEN 'Reopened' ELSE 'InProgress' END
    WHEN 'Resolved' THEN 'Solved'
    ELSE 'Closed' END;

ALTER TABLE desk.tickets ALTER COLUMN stage_id SET NOT NULL;

ALTER TABLE desk.tickets ALTER COLUMN stage_since SET NOT NULL;

CREATE INDEX ix_tickets_stage_id ON desk.tickets (stage_id);

ALTER TABLE desk.tickets ADD CONSTRAINT fk_tickets_ticket_stage_stage_id FOREIGN KEY (stage_id) REFERENCES desk.stages (id) ON DELETE RESTRICT;
