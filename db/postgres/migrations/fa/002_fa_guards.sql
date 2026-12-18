-- Fixed assets guards (fa). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The fa schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION fa.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on fa.% is not allowed: fixed-asset records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) Category codes never change.
CREATE OR REPLACE FUNCTION fa.fn_category_code_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code THEN
        RAISE EXCEPTION 'Asset category % code cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_asset_categories_code_fixed
    BEFORE UPDATE ON fa.asset_categories
    FOR EACH ROW EXECUTE FUNCTION fa.fn_category_code_fixed();

-- 2) Once an asset is in the ledger, its terms are fixed, depreciation only grows and disposal is final.
CREATE OR REPLACE FUNCTION fa.fn_asset_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number THEN
        RAISE EXCEPTION 'Asset % number cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.category_id <> OLD.category_id OR NEW.acquisition_date <> OLD.acquisition_date
        OR NEW.cost <> OLD.cost OR NEW.residual_value <> OLD.residual_value
        OR NEW.funding_account_code <> OLD.funding_account_code OR NEW.method <> OLD.method
        OR NEW.useful_life_months IS DISTINCT FROM OLD.useful_life_months
        OR NEW.annual_rate_percent IS DISTINCT FROM OLD.annual_rate_percent
        OR NEW.asset_account_code <> OLD.asset_account_code
        OR NEW.accumulated_depreciation_account_code <> OLD.accumulated_depreciation_account_code
        OR NEW.depreciation_expense_account_code <> OLD.depreciation_expense_account_code
        OR NEW.disposal_account_code <> OLD.disposal_account_code
        OR NEW.depreciation_start_month <> OLD.depreciation_start_month
        OR NEW.opening_accumulated_depreciation <> OLD.opening_accumulated_depreciation
        OR NEW.accumulated_depreciation < OLD.accumulated_depreciation
        OR NEW.status <> OLD.status) THEN
        RAISE EXCEPTION 'Asset % is posted: its terms cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.disposed_on IS NOT NULL AND (NEW.disposed_on IS DISTINCT FROM OLD.disposed_on OR NEW.accumulated_depreciation <> OLD.accumulated_depreciation) THEN
        RAISE EXCEPTION 'Asset % is disposed', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_assets_posted_fixed
    BEFORE UPDATE ON fa.assets
    FOR EACH ROW EXECUTE FUNCTION fa.fn_asset_posted_fixed();

-- 3) Posted runs and disposals are frozen.
CREATE OR REPLACE FUNCTION fa.fn_document_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.journal_id IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_depreciation_runs_posted_fixed
    BEFORE UPDATE ON fa.depreciation_runs
    FOR EACH ROW EXECUTE FUNCTION fa.fn_document_posted_fixed();

CREATE TRIGGER trg_disposals_posted_fixed
    BEFORE UPDATE ON fa.disposals
    FOR EACH ROW EXECUTE FUNCTION fa.fn_document_posted_fixed();

-- 4) Nothing is deleted; run lines never change.
CREATE TRIGGER trg_asset_categories_no_delete BEFORE DELETE ON fa.asset_categories FOR EACH ROW EXECUTE FUNCTION fa.fn_block_change();
CREATE TRIGGER trg_assets_no_delete BEFORE DELETE ON fa.assets FOR EACH ROW EXECUTE FUNCTION fa.fn_block_change();
CREATE TRIGGER trg_depreciation_runs_no_delete BEFORE DELETE ON fa.depreciation_runs FOR EACH ROW EXECUTE FUNCTION fa.fn_block_change();
CREATE TRIGGER trg_disposals_no_delete BEFORE DELETE ON fa.disposals FOR EACH ROW EXECUTE FUNCTION fa.fn_block_change();
CREATE TRIGGER trg_depreciation_run_lines_frozen BEFORE UPDATE OR DELETE ON fa.depreciation_run_lines FOR EACH ROW EXECUTE FUNCTION fa.fn_block_change();
