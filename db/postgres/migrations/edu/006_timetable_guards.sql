-- Timetable guards (edu). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Lessons and cover are working data (regenerated, moved, replanned); timetables and their setup are kept.

CREATE OR REPLACE FUNCTION edu.fn_timetable_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.term_id <> OLD.term_id OR NEW.year <> OLD.year THEN
        RAISE EXCEPTION 'Timetable % code and term cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_timetables_rules BEFORE UPDATE ON edu.timetables FOR EACH ROW EXECUTE FUNCTION edu.fn_timetable_rules();
CREATE TRIGGER trg_timetables_no_delete BEFORE DELETE ON edu.timetables FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_timetable_requirements_frozen BEFORE UPDATE OR DELETE ON edu.timetable_requirements FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_teacher_unavailability_frozen BEFORE UPDATE OR DELETE ON edu.teacher_unavailability FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
