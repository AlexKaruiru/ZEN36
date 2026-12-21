-- Education guards (edu). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The edu schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION edu.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on edu.% is not allowed: school records are kept', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Keys other records and AR invoices point at never change.
CREATE OR REPLACE FUNCTION edu.fn_keys_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF (TG_TABLE_NAME = 'students' AND (NEW.admission_no <> OLD.admission_no OR NEW.customer_code <> OLD.customer_code))
       OR (TG_TABLE_NAME = 'streams' AND (NEW.code <> OLD.code OR NEW.grade_id <> OLD.grade_id))
       OR (TG_TABLE_NAME IN ('terms', 'grades', 'subjects', 'exams') AND NEW.code <> OLD.code)
       OR (TG_TABLE_NAME = 'exams' AND (NEW.term_id <> OLD.term_id OR NEW.out_of <> OLD.out_of)) THEN
        RAISE EXCEPTION 'edu.%: codes and keys cannot change', TG_TABLE_NAME USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_students_keys BEFORE UPDATE ON edu.students FOR EACH ROW EXECUTE FUNCTION edu.fn_keys_fixed();
CREATE TRIGGER trg_streams_keys BEFORE UPDATE ON edu.streams FOR EACH ROW EXECUTE FUNCTION edu.fn_keys_fixed();
CREATE TRIGGER trg_terms_keys BEFORE UPDATE ON edu.terms FOR EACH ROW EXECUTE FUNCTION edu.fn_keys_fixed();
CREATE TRIGGER trg_grades_keys BEFORE UPDATE ON edu.grades FOR EACH ROW EXECUTE FUNCTION edu.fn_keys_fixed();
CREATE TRIGGER trg_subjects_keys BEFORE UPDATE ON edu.subjects FOR EACH ROW EXECUTE FUNCTION edu.fn_keys_fixed();
CREATE TRIGGER trg_exams_keys BEFORE UPDATE ON edu.exams FOR EACH ROW EXECUTE FUNCTION edu.fn_keys_fixed();

-- 2) Marks of a published exam are locked (reopen the exam to correct them).
CREATE OR REPLACE FUNCTION edu.fn_marks_open() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM edu.exams e WHERE e.id = COALESCE(NEW.exam_id, OLD.exam_id) AND e.published_at IS NOT NULL)
       OR (TG_OP = 'UPDATE' AND (NEW.exam_id <> OLD.exam_id OR NEW.student_id <> OLD.student_id OR NEW.subject_id <> OLD.subject_id)) THEN
        RAISE EXCEPTION 'Marks of a published exam cannot change' USING ERRCODE = 'check_violation';
    END IF;
    RETURN COALESCE(NEW, OLD);
END $$;

CREATE TRIGGER trg_marks_open BEFORE INSERT OR UPDATE OR DELETE ON edu.marks FOR EACH ROW EXECUTE FUNCTION edu.fn_marks_open();

-- 3) A billed fee structure keeps its lines.
CREATE OR REPLACE FUNCTION edu.fn_fee_lines_open() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM edu.fee_structures f WHERE f.id = COALESCE(NEW.structure_id, OLD.structure_id) AND f.billed) THEN
        RAISE EXCEPTION 'Fee structure is billed: its lines cannot change' USING ERRCODE = 'check_violation';
    END IF;
    RETURN COALESCE(NEW, OLD);
END $$;

CREATE TRIGGER trg_fee_lines_open BEFORE INSERT OR UPDATE OR DELETE ON edu.fee_lines FOR EACH ROW EXECUTE FUNCTION edu.fn_fee_lines_open();

-- 4) Nothing else is deleted; billing records, grade bands and combination parts never change.
CREATE TRIGGER trg_terms_no_delete BEFORE DELETE ON edu.terms FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_grades_no_delete BEFORE DELETE ON edu.grades FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_streams_no_delete BEFORE DELETE ON edu.streams FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_subjects_no_delete BEFORE DELETE ON edu.subjects FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_students_no_delete BEFORE DELETE ON edu.students FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_enrolments_no_delete BEFORE DELETE ON edu.enrolments FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_teaching_assignments_no_delete BEFORE DELETE ON edu.teaching_assignments FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_exams_no_delete BEFORE DELETE ON edu.exams FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_combinations_no_delete BEFORE DELETE ON edu.combinations FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_fee_structures_no_delete BEFORE DELETE ON edu.fee_structures FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_grading_scales_no_delete BEFORE DELETE ON edu.grading_scales FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_fee_billings_frozen BEFORE UPDATE OR DELETE ON edu.fee_billings FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_grade_bands_frozen BEFORE UPDATE OR DELETE ON edu.grade_bands FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
CREATE TRIGGER trg_combination_parts_frozen BEFORE UPDATE OR DELETE ON edu.combination_parts FOR EACH ROW EXECUTE FUNCTION edu.fn_block_change();
