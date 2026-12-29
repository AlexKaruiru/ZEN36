-- RebillRejected (prj). Generated from the EF model on 2026-12-29; reviewed by: Claude (new empty column, wider rules, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE prj.invoices ADD rejected_on date;

-- What was billed is freed only when its invoice was rejected: checked at commit, when all rows are written.
CREATE OR REPLACE FUNCTION prj.fn_freed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM prj.invoices i WHERE i.project_id = OLD.project_id AND i.invoice_number = OLD.invoice_number AND i.rejected_on IS NOT NULL) THEN
        RAISE EXCEPTION 'What invoice % billed is freed only after it was rejected', OLD.invoice_number USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NULL;
END $$;

-- 1) An invoice changes once: when its rejection is noted.
CREATE OR REPLACE FUNCTION prj.fn_invoice_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.rejected_on IS NOT NULL OR NEW.rejected_on IS NULL OR (to_jsonb(NEW) - 'rejected_on') IS DISTINCT FROM (to_jsonb(OLD) - 'rejected_on') THEN
        RAISE EXCEPTION 'Invoice % of a project cannot change', OLD.invoice_number USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END $$;

DROP TRIGGER trg_invoices_frozen ON prj.invoices;
CREATE TRIGGER trg_invoices_rules BEFORE UPDATE ON prj.invoices FOR EACH ROW EXECUTE FUNCTION prj.fn_invoice_rules();
CREATE TRIGGER trg_invoices_no_delete BEFORE DELETE ON prj.invoices FOR EACH ROW EXECUTE FUNCTION prj.fn_block_change();

-- 2) An invoiced milestone only goes back to reached.
CREATE OR REPLACE FUNCTION prj.fn_milestone_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.status <> 2 OR NEW.invoice_number IS NOT NULL
        OR (to_jsonb(NEW) - ARRAY['status', 'invoice_number']) IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['status', 'invoice_number']) THEN
        RAISE EXCEPTION 'An invoiced milestone cannot change' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END $$;

DROP TRIGGER trg_milestones_invoiced ON prj.milestones;
CREATE TRIGGER trg_milestones_invoiced BEFORE UPDATE ON prj.milestones FOR EACH ROW WHEN (OLD.status = 3) EXECUTE FUNCTION prj.fn_milestone_rules();
CREATE CONSTRAINT TRIGGER trg_milestones_freed AFTER UPDATE ON prj.milestones DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW WHEN (OLD.invoice_number IS NOT NULL AND NEW.invoice_number IS NULL) EXECUTE FUNCTION prj.fn_freed();

-- 3) Approved time and costs get their invoice number, or lose it again.
CREATE OR REPLACE FUNCTION prj.fn_time_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF OLD.status NOT IN (1, 4) THEN
            RAISE EXCEPTION 'Submitted or approved time cannot be deleted' USING ERRCODE = 'restrict_violation';
        END IF;
        RETURN OLD;
    END IF;
    IF OLD.status = 3 AND ((OLD.invoice_number IS NOT NULL AND NEW.invoice_number IS NOT NULL)
        OR (NEW.project_id, NEW.task_id, NEW.person, NEW.work_date, NEW.hours, NEW.billable, NEW.cost_rate, NEW.bill_rate, NEW.status)
            IS DISTINCT FROM (OLD.project_id, OLD.task_id, OLD.person, OLD.work_date, OLD.hours, OLD.billable, OLD.cost_rate, OLD.bill_rate, OLD.status)) THEN
        RAISE EXCEPTION 'Approved time cannot change' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE CONSTRAINT TRIGGER trg_time_entries_freed AFTER UPDATE ON prj.time_entries DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW WHEN (OLD.invoice_number IS NOT NULL AND NEW.invoice_number IS NULL) EXECUTE FUNCTION prj.fn_freed();

CREATE OR REPLACE FUNCTION prj.fn_cost_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF OLD.source <> 1 OR OLD.invoice_number IS NOT NULL THEN
            RAISE EXCEPTION 'Only a manual cost not yet invoiced can be deleted' USING ERRCODE = 'restrict_violation';
        END IF;
        RETURN OLD;
    END IF;
    IF (OLD.invoice_number IS NOT NULL AND NEW.invoice_number IS NOT NULL)
        OR (NEW.project_id, NEW.task_id, NEW.cost_date, NEW.type, NEW.amount, NEW.billable, NEW.bill_amount, NEW.source, NEW.source_key)
            IS DISTINCT FROM (OLD.project_id, OLD.task_id, OLD.cost_date, OLD.type, OLD.amount, OLD.billable, OLD.bill_amount, OLD.source, OLD.source_key) THEN
        RAISE EXCEPTION 'A project cost cannot change' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE CONSTRAINT TRIGGER trg_costs_freed AFTER UPDATE ON prj.costs DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW WHEN (OLD.invoice_number IS NOT NULL AND NEW.invoice_number IS NULL) EXECUTE FUNCTION prj.fn_freed();
