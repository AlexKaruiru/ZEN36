-- Reporting guards (rpt). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The rpt schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION rpt.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on rpt.% is not allowed: report runs and files are kept as evidence of what was produced', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) A run and its file are written once (who ran what, with which parameters, and the file's SHA-256).
CREATE TRIGGER trg_report_runs_frozen BEFORE UPDATE OR DELETE ON rpt.report_runs FOR EACH ROW EXECUTE FUNCTION rpt.fn_block_change();
CREATE TRIGGER trg_report_files_frozen BEFORE UPDATE OR DELETE ON rpt.report_files FOR EACH ROW EXECUTE FUNCTION rpt.fn_block_change();

-- 2) A schedule keeps its report, owner and format (its runs refer to them); switch it off instead of deleting it.
CREATE OR REPLACE FUNCTION rpt.fn_schedule_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.report_code <> OLD.report_code OR NEW.owner <> OLD.owner OR NEW.format <> OLD.format THEN
        RAISE EXCEPTION 'Schedule % cannot change its report, owner or format', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_report_schedules_rules BEFORE UPDATE ON rpt.report_schedules FOR EACH ROW EXECUTE FUNCTION rpt.fn_schedule_rules();
CREATE TRIGGER trg_report_schedules_no_delete BEFORE DELETE ON rpt.report_schedules FOR EACH ROW EXECUTE FUNCTION rpt.fn_block_change();
