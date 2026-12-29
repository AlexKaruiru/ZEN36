-- Leaving and clearance (hr): guards. Hand-written; reviewed by: Claude (triggers only).

-- 1) Whose record it is never changes; cleared or withdrawn it is closed: what is paid rests on it.
CREATE OR REPLACE FUNCTION hr.fn_departure_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.cleared_at IS NOT NULL OR OLD.withdrawn_at IS NOT NULL THEN
        RAISE EXCEPTION '% is closed and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF (NEW.number, NEW.employee_id, NEW.notice_on) IS DISTINCT FROM (OLD.number, OLD.employee_id, OLD.notice_on) THEN
        RAISE EXCEPTION 'Whose leaving % is cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_departures_fixed BEFORE UPDATE ON hr.departures FOR EACH ROW EXECUTE FUNCTION hr.fn_departure_fixed();
CREATE TRIGGER trg_departures_no_delete BEFORE DELETE ON hr.departures FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();

-- 2) So is its list.
CREATE OR REPLACE FUNCTION hr.fn_clearance_open() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM hr.departures d WHERE d.id = NEW.departure_id AND (d.cleared_at IS NOT NULL OR d.withdrawn_at IS NOT NULL)) THEN
        RAISE EXCEPTION 'The clearance is closed and cannot change' USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_clearance_items_open BEFORE INSERT OR UPDATE ON hr.clearance_items FOR EACH ROW EXECUTE FUNCTION hr.fn_clearance_open();
CREATE TRIGGER trg_clearance_items_no_delete BEFORE DELETE ON hr.clearance_items FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
