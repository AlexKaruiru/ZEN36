-- Correct waiting contracts (legal). Hand-written; reviewed by: Claude (trigger function only, no data change).
-- A contract that still waits for approval may be corrected, its dates too. Everything else stays as in 002.

CREATE OR REPLACE FUNCTION legal.fn_contract_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number THEN
        RAISE EXCEPTION 'Contract % number cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.status = 'Pending' THEN
        RETURN NEW;
    END IF;
    IF NEW.start_date <> OLD.start_date THEN
        RAISE EXCEPTION 'Contract % start date cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.terminated_on IS NOT NULL OR OLD.status = 'Rejected' THEN
        RAISE EXCEPTION 'Contract % is closed and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.end_date IS NOT NULL AND (NEW.end_date IS NULL OR NEW.end_date < OLD.end_date) THEN
        RAISE EXCEPTION 'Contract % end date can only be extended', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;
