-- RebillRejected (hms). Generated from the EF model on 2026-12-29; reviewed by: Claude (new empty column, wider rules, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DROP INDEX hms.ix_visit_invoices_visit_id_party;

ALTER TABLE hms.visit_invoices ADD rejected_on date;

CREATE UNIQUE INDEX ix_visit_invoices_visit_id_party ON hms.visit_invoices (visit_id, party) WHERE rejected_on IS NULL;

-- A billed visit still never changes, except that it is opened again after finance rejected an invoice of it.
CREATE OR REPLACE FUNCTION hms.fn_closed_visit() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.closed_at IS NOT NULL
        OR (to_jsonb(NEW) - ARRAY['closed_at', 'stage', 'modified_at', 'modified_by'])
            IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['closed_at', 'stage', 'modified_at', 'modified_by']) THEN
        RAISE EXCEPTION 'UPDATE on hms.visits is not allowed: medical and billing records are kept' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END $$;

DROP TRIGGER trg_visits_closed ON hms.visits;
CREATE TRIGGER trg_visits_closed BEFORE UPDATE ON hms.visits FOR EACH ROW WHEN (OLD.closed_at IS NOT NULL) EXECUTE FUNCTION hms.fn_closed_visit();

-- Checked at commit, when both the visit and its invoices are written.
CREATE OR REPLACE FUNCTION hms.fn_visit_reopened() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM hms.visit_invoices i WHERE i.visit_id = NEW.id AND i.rejected_on IS NOT NULL) THEN
        RAISE EXCEPTION 'Visit % is opened again only after an invoice of it was rejected', NEW.visit_no USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NULL;
END $$;

CREATE CONSTRAINT TRIGGER trg_visits_reopened AFTER UPDATE ON hms.visits DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW WHEN (OLD.closed_at IS NOT NULL AND NEW.closed_at IS NULL) EXECUTE FUNCTION hms.fn_visit_reopened();

-- A rejected invoice is history: nothing on it changes any more.
CREATE TRIGGER trg_visit_invoices_rejected BEFORE UPDATE ON hms.visit_invoices FOR EACH ROW WHEN (OLD.rejected_on IS NOT NULL) EXECUTE FUNCTION hms.fn_block_change();
