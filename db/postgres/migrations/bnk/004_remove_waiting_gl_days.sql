-- Remove waiting GL days (bnk). Hand-written; reviewed by: Claude (triggers only, no data change).
-- A day of core banking totals that is not posted may be taken away, to import the right one. Posted days stay as in 002.

CREATE OR REPLACE FUNCTION bnk.fn_gl_line_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' AND EXISTS (SELECT 1 FROM bnk.gl_batches b WHERE b.id = OLD.batch_id AND b.status = 1) THEN
        RETURN OLD;
    END IF;
    RAISE EXCEPTION '% on bnk.gl_lines is not allowed: imported totals stay as received', TG_OP USING ERRCODE = 'restrict_violation';
END $$;

DROP TRIGGER trg_gl_lines_frozen ON bnk.gl_lines;
CREATE TRIGGER trg_gl_lines_frozen BEFORE UPDATE OR DELETE ON bnk.gl_lines FOR EACH ROW EXECUTE FUNCTION bnk.fn_gl_line_rules();

DROP TRIGGER trg_gl_batches_no_delete ON bnk.gl_batches;
CREATE TRIGGER trg_gl_batches_no_delete BEFORE DELETE ON bnk.gl_batches FOR EACH ROW WHEN (OLD.status <> 1) EXECUTE FUNCTION bnk.fn_block_change();
