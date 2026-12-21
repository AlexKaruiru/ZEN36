-- Duty roster and boarding guards (edu). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Duty assignments (replanned) and boarding allocations (day scholar) may be deleted; the rest is kept.

CREATE OR REPLACE FUNCTION edu.fn_duty_boarding_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF (TG_TABLE_NAME = 'dormitories' AND NEW.code <> OLD.code)
       OR (TG_TABLE_NAME = 'duty_rosters' AND (NEW.code <> OLD.code OR NEW.term_id <> OLD.term_id))
       OR (TG_TABLE_NAME = 'exeats' AND (OLD.returned_at IS NOT NULL OR NEW.student_id <> OLD.student_id OR NEW.left_at <> OLD.left_at)) THEN
        RAISE EXCEPTION 'edu.%: this record or its key cannot change', TG_TABLE_NAME USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_dormitories_rules BEFORE UPDATE ON edu.dormitories FOR EACH ROW EXECUTE FUNCTION edu.fn_duty_boarding_rules();
CREATE TRIGGER trg_duty_rosters_rules BEFORE UPDATE ON edu.duty_rosters FOR EACH ROW EXECUTE FUNCTION edu.fn_duty_boarding_rules();
CREATE TRIGGER trg_exeats_rules BEFORE UPDATE ON edu.exeats FOR EACH ROW EXECUTE FUNCTION edu.fn_duty_boarding_rules();

CREATE TRIGGER trg_dormitories_no_delete BEFORE DELETE ON edu.dormitories FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_duty_rosters_no_delete BEFORE DELETE ON edu.duty_rosters FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_exeats_no_delete BEFORE DELETE ON edu.exeats FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
