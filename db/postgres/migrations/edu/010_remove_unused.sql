-- What was made by mistake and never used can be removed: an exam without marks, a combination (only the way results are put
-- together), a duty roster that has not started and a draft timetable. The rest of the school records are still kept.
-- Foreign keys already stop an exam with marks or in a combination.
DROP TRIGGER trg_exams_no_delete ON edu.exams;
DROP TRIGGER trg_combinations_no_delete ON edu.combinations;
DROP TRIGGER trg_combination_parts_frozen ON edu.combination_parts;
DROP TRIGGER trg_duty_rosters_no_delete ON edu.duty_rosters;
DROP TRIGGER trg_timetables_no_delete ON edu.timetables;
DROP TRIGGER trg_timetable_requirements_frozen ON edu.timetable_requirements;
DROP TRIGGER trg_teacher_unavailability_frozen ON edu.teacher_unavailability;

CREATE TRIGGER trg_exams_no_delete BEFORE DELETE ON edu.exams
    FOR EACH ROW WHEN (OLD.published_at IS NOT NULL) EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_combination_parts_frozen BEFORE UPDATE ON edu.combination_parts
    FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_duty_rosters_no_delete BEFORE DELETE ON edu.duty_rosters
    FOR EACH ROW WHEN (OLD.start_date <= CURRENT_DATE - 1) EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_timetables_no_delete BEFORE DELETE ON edu.timetables
    FOR EACH ROW WHEN (OLD.published_at IS NOT NULL) EXECUTE FUNCTION edu.fn_block_change();

CREATE FUNCTION edu.fn_draft_timetable_only() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'UPDATE' OR EXISTS (SELECT 1 FROM edu.timetables t WHERE t.id = OLD.timetable_id AND t.published_at IS NOT NULL) THEN
        RAISE EXCEPTION '% on edu.% is not allowed: the timetable is published', TG_OP, TG_TABLE_NAME USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

CREATE TRIGGER trg_timetable_requirements_frozen BEFORE UPDATE OR DELETE ON edu.timetable_requirements
    FOR EACH ROW EXECUTE FUNCTION edu.fn_draft_timetable_only();
CREATE TRIGGER trg_teacher_unavailability_frozen BEFORE UPDATE OR DELETE ON edu.teacher_unavailability
    FOR EACH ROW EXECUTE FUNCTION edu.fn_draft_timetable_only();
