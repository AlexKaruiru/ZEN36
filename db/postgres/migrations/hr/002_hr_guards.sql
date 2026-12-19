-- HR guards (hr). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The hr schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION hr.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on hr.% is not allowed: payroll records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) A posted payroll run is frozen.
CREATE OR REPLACE FUNCTION hr.fn_run_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.journal_id IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_payroll_runs_posted_fixed BEFORE UPDATE ON hr.payroll_runs FOR EACH ROW EXECUTE FUNCTION hr.fn_run_posted_fixed();

-- 2) Employee and pay item codes never change (payslips and assignments refer to them).
CREATE OR REPLACE FUNCTION hr.fn_code_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code THEN
        RAISE EXCEPTION 'hr.% code % cannot change', TG_TABLE_NAME, OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_employees_code_fixed BEFORE UPDATE ON hr.employees FOR EACH ROW EXECUTE FUNCTION hr.fn_code_fixed();
CREATE TRIGGER trg_pay_items_code_fixed BEFORE UPDATE ON hr.pay_items FOR EACH ROW EXECUTE FUNCTION hr.fn_code_fixed();

-- 3) Nothing is deleted (employee pay item assignments may be replaced); rate versions, payslips and their lines never change.
CREATE TRIGGER trg_employees_no_delete BEFORE DELETE ON hr.employees FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_pay_items_no_delete BEFORE DELETE ON hr.pay_items FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_payroll_runs_no_delete BEFORE DELETE ON hr.payroll_runs FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_pay_item_rates_frozen BEFORE UPDATE OR DELETE ON hr.pay_item_rates FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_pay_item_bands_frozen BEFORE UPDATE OR DELETE ON hr.pay_item_bands FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_payslips_frozen BEFORE UPDATE OR DELETE ON hr.payslips FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
CREATE TRIGGER trg_payslip_lines_frozen BEFORE UPDATE OR DELETE ON hr.payslip_lines FOR EACH ROW EXECUTE FUNCTION hr.fn_block_change();
