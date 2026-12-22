-- Fix for the edu key guards (edu). Hand-written; reviewed by: Claude (functions only, no data change).
-- 002 and 004 tested every table's columns in one expression; PostgreSQL resolves NEW.<column> for the whole
-- expression, so updating any table without those columns failed ("record new has no field ..."). Same rules,
-- one branch per table. The triggers keep pointing at these functions.

CREATE OR REPLACE FUNCTION edu.fn_keys_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    changed boolean := false;
BEGIN
    IF TG_TABLE_NAME = 'students' THEN
        changed := NEW.admission_no <> OLD.admission_no OR NEW.customer_code IS DISTINCT FROM OLD.customer_code;
    ELSIF TG_TABLE_NAME = 'streams' THEN
        changed := NEW.code <> OLD.code OR NEW.grade_id <> OLD.grade_id;
    ELSIF TG_TABLE_NAME = 'exams' THEN
        changed := NEW.code <> OLD.code OR NEW.term_id <> OLD.term_id OR NEW.out_of <> OLD.out_of;
    ELSIF TG_TABLE_NAME IN ('terms', 'grades', 'subjects') THEN
        changed := NEW.code <> OLD.code;
    END IF;

    IF changed THEN
        RAISE EXCEPTION 'edu.%: codes and keys cannot change', TG_TABLE_NAME USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE OR REPLACE FUNCTION edu.fn_duty_boarding_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    refused boolean := false;
BEGIN
    IF TG_TABLE_NAME = 'dormitories' THEN
        refused := NEW.code <> OLD.code;
    ELSIF TG_TABLE_NAME = 'duty_rosters' THEN
        refused := NEW.code <> OLD.code OR NEW.term_id <> OLD.term_id;
    ELSIF TG_TABLE_NAME = 'exeats' THEN
        refused := OLD.returned_at IS NOT NULL OR NEW.student_id <> OLD.student_id OR NEW.left_at <> OLD.left_at;
    END IF;

    IF refused THEN
        RAISE EXCEPTION 'edu.%: this record or its key cannot change', TG_TABLE_NAME USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;
