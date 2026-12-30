-- Contracts, suspensions and coming back (hr): guards. Hand-written; reviewed by: Claude (triggers only).

-- 1) Whose contract it is never changes; cancelled, or with a later one that counts, it is history.
CREATE OR REPLACE FUNCTION hr.fn_staff_contract_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.cancelled_at IS NOT NULL OR EXISTS (
        SELECT 1 FROM hr.staff_contracts c WHERE c.employee_id = OLD.employee_id AND c.starts_on > OLD.starts_on AND c.cancelled_at IS NULL) THEN
        RAISE EXCEPTION '% is history and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF (NEW.number, NEW.employee_id) IS DISTINCT FROM (OLD.number, OLD.employee_id) THEN
        RAISE EXCEPTION 'Whose contract % is cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_staff_contracts_fixed BEFORE UPDATE ON hr.staff_contracts FOR EACH ROW EXECUTE FUNCTION hr.fn_staff_contract_fixed();
CREATE TRIGGER trg_staff_contracts_no_delete BEFORE DELETE ON hr.staff_contracts FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();

-- 2) A suspension: whose and since when never changes; ended or cancelled it is closed.
CREATE OR REPLACE FUNCTION hr.fn_suspension_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.ended_on IS NOT NULL OR OLD.cancelled_at IS NOT NULL THEN
        RAISE EXCEPTION '% is closed and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF (NEW.number, NEW.employee_id, NEW.from_date) IS DISTINCT FROM (OLD.number, OLD.employee_id, OLD.from_date) THEN
        RAISE EXCEPTION 'Whose suspension % is cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_suspensions_fixed BEFORE UPDATE ON hr.suspensions FOR EACH ROW EXECUTE FUNCTION hr.fn_suspension_fixed();
CREATE TRIGGER trg_suspensions_no_delete BEFORE DELETE ON hr.suspensions FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();

-- 3) Which record somebody came back from is set once, when the new one is made.
CREATE OR REPLACE FUNCTION hr.fn_previous_code_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.previous_code IS DISTINCT FROM OLD.previous_code THEN
        RAISE EXCEPTION 'Where % came from cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_employees_previous_code_fixed BEFORE UPDATE ON hr.employees FOR EACH ROW EXECUTE FUNCTION hr.fn_previous_code_fixed();
