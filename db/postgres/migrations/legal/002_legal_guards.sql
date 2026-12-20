-- Legal guards (legal). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The legal schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION legal.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on legal.% is not allowed: legal records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Contracts keep their number; once terminated or rejected they do not change; the end date only moves later.
CREATE OR REPLACE FUNCTION legal.fn_contract_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.start_date <> OLD.start_date THEN
        RAISE EXCEPTION 'Contract % number and start date cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.terminated_on IS NOT NULL OR OLD.status = 'Rejected' THEN
        RAISE EXCEPTION 'Contract % is closed and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.end_date IS NOT NULL AND (NEW.end_date IS NULL OR NEW.end_date < OLD.end_date) THEN
        RAISE EXCEPTION 'Contract % end date can only be extended', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_contracts_rules BEFORE UPDATE ON legal.contracts FOR EACH ROW EXECUTE FUNCTION legal.fn_contract_rules();

-- 2) A closed case does not change.
CREATE OR REPLACE FUNCTION legal.fn_case_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR OLD.closed_on IS NOT NULL THEN
        RAISE EXCEPTION 'Case % is closed or its number changed', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_cases_rules BEFORE UPDATE ON legal.cases FOR EACH ROW EXECUTE FUNCTION legal.fn_case_rules();

-- 3) Nothing is deleted; history rows (renewals, case events, completions) and fees never change.
CREATE TRIGGER trg_contracts_no_delete BEFORE DELETE ON legal.contracts FOR EACH ROW EXECUTE FUNCTION legal.fn_block_change();
CREATE TRIGGER trg_cases_no_delete BEFORE DELETE ON legal.cases FOR EACH ROW EXECUTE FUNCTION legal.fn_block_change();
CREATE TRIGGER trg_obligations_no_delete BEFORE DELETE ON legal.obligations FOR EACH ROW EXECUTE FUNCTION legal.fn_block_change();
CREATE TRIGGER trg_contract_renewals_frozen BEFORE UPDATE OR DELETE ON legal.contract_renewals FOR EACH ROW EXECUTE FUNCTION legal.fn_block_change();
CREATE TRIGGER trg_case_events_frozen BEFORE UPDATE OR DELETE ON legal.case_events FOR EACH ROW EXECUTE FUNCTION legal.fn_block_change();
CREATE TRIGGER trg_obligation_completions_frozen BEFORE UPDATE OR DELETE ON legal.obligation_completions FOR EACH ROW EXECUTE FUNCTION legal.fn_block_change();
CREATE TRIGGER trg_legal_fees_frozen BEFORE UPDATE OR DELETE ON legal.legal_fees FOR EACH ROW EXECUTE FUNCTION legal.fn_block_change();
