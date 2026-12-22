-- Projects guards (prj). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Approved time, invoiced costs and milestones, and invoices stay as they are; closed projects are final.

CREATE OR REPLACE FUNCTION prj.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on prj.% is not allowed: project records are kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Projects, tasks, milestones and invoices are never deleted; a project code never changes; a closed project never changes.
CREATE OR REPLACE FUNCTION prj.fn_project_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status = 4 THEN
        RAISE EXCEPTION 'Project % is closed', OLD.code USING ERRCODE = 'restrict_violation';
    END IF;
    IF NEW.code <> OLD.code THEN
        RAISE EXCEPTION 'Project code % cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_projects_rules BEFORE UPDATE ON prj.projects FOR EACH ROW EXECUTE FUNCTION prj.fn_project_rules();
CREATE TRIGGER trg_projects_no_delete BEFORE DELETE ON prj.projects FOR EACH ROW EXECUTE FUNCTION prj.fn_block_change();
CREATE TRIGGER trg_tasks_no_delete BEFORE DELETE ON prj.tasks FOR EACH ROW EXECUTE FUNCTION prj.fn_block_change();
CREATE TRIGGER trg_milestones_no_delete BEFORE DELETE ON prj.milestones FOR EACH ROW EXECUTE FUNCTION prj.fn_block_change();
CREATE TRIGGER trg_invoices_frozen BEFORE UPDATE OR DELETE ON prj.invoices FOR EACH ROW EXECUTE FUNCTION prj.fn_block_change();

-- 2) An invoiced milestone never changes.
CREATE TRIGGER trg_milestones_invoiced BEFORE UPDATE ON prj.milestones FOR EACH ROW WHEN (OLD.status = 3) EXECUTE FUNCTION prj.fn_block_change();

-- 3) Approved time changes only by getting its invoice number once; only draft or rejected time is deleted.
CREATE OR REPLACE FUNCTION prj.fn_time_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF OLD.status NOT IN (1, 4) THEN
            RAISE EXCEPTION 'Submitted or approved time cannot be deleted' USING ERRCODE = 'restrict_violation';
        END IF;
        RETURN OLD;
    END IF;
    IF OLD.status = 3 AND (OLD.invoice_number IS NOT NULL
        OR (NEW.project_id, NEW.task_id, NEW.person, NEW.work_date, NEW.hours, NEW.billable, NEW.cost_rate, NEW.bill_rate, NEW.status)
            IS DISTINCT FROM (OLD.project_id, OLD.task_id, OLD.person, OLD.work_date, OLD.hours, OLD.billable, OLD.cost_rate, OLD.bill_rate, OLD.status)) THEN
        RAISE EXCEPTION 'Approved time cannot change' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_time_entries_rules BEFORE UPDATE OR DELETE ON prj.time_entries FOR EACH ROW EXECUTE FUNCTION prj.fn_time_rules();

-- 4) Costs change only by getting their invoice number once; only a manual cost not yet invoiced is deleted.
CREATE OR REPLACE FUNCTION prj.fn_cost_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF OLD.source <> 1 OR OLD.invoice_number IS NOT NULL THEN
            RAISE EXCEPTION 'Only a manual cost not yet invoiced can be deleted' USING ERRCODE = 'restrict_violation';
        END IF;
        RETURN OLD;
    END IF;
    IF OLD.invoice_number IS NOT NULL
        OR (NEW.project_id, NEW.task_id, NEW.cost_date, NEW.type, NEW.amount, NEW.billable, NEW.bill_amount, NEW.source, NEW.source_key)
            IS DISTINCT FROM (OLD.project_id, OLD.task_id, OLD.cost_date, OLD.type, OLD.amount, OLD.billable, OLD.bill_amount, OLD.source, OLD.source_key) THEN
        RAISE EXCEPTION 'A project cost cannot change' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_costs_rules BEFORE UPDATE OR DELETE ON prj.costs FOR EACH ROW EXECUTE FUNCTION prj.fn_cost_rules();
