-- Budget guards (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) A budget's code and months never change (reports and other modules refer to them); budgets are never deleted.
--    Lines may be replaced (an edit deletes and re-inserts them and sends the budget back for approval).
CREATE OR REPLACE FUNCTION ledger.fn_budget_terms_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.start_month <> OLD.start_month OR NEW.months <> OLD.months THEN
        RAISE EXCEPTION 'Budget % code, start month and months cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_budgets_terms_fixed
    BEFORE UPDATE ON ledger.budgets
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_budget_terms_fixed();

CREATE TRIGGER trg_budgets_no_delete
    BEFORE DELETE ON ledger.budgets
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
