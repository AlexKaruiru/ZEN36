-- Guards for adjustments and transfers (fa). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Replaces the posted-asset guard from 002: a posted asset's cost may now rise, but only together with a new
-- rebase (that is what posting an addition or revaluation does). Everything else stays as in 002.

CREATE OR REPLACE FUNCTION fa.fn_asset_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    rebased boolean := NEW.rebase_month IS DISTINCT FROM OLD.rebase_month OR NEW.rebase_accumulated <> OLD.rebase_accumulated;
BEGIN
    IF NEW.number <> OLD.number THEN
        RAISE EXCEPTION 'Asset % number cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.category_id <> OLD.category_id OR NEW.acquisition_date <> OLD.acquisition_date
        OR NEW.cost < OLD.cost OR (NEW.cost <> OLD.cost AND NOT rebased)
        OR NEW.residual_value <> OLD.residual_value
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
    IF OLD.journal_id IS NULL AND rebased THEN
        RAISE EXCEPTION 'Asset % is not posted: it cannot be adjusted', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.disposed_on IS NOT NULL AND (NEW.disposed_on IS DISTINCT FROM OLD.disposed_on OR NEW.accumulated_depreciation <> OLD.accumulated_depreciation
        OR NEW.cost <> OLD.cost) THEN
        RAISE EXCEPTION 'Asset % is disposed', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_adjustments_posted_fixed
    BEFORE UPDATE ON fa.adjustments
    FOR EACH ROW EXECUTE FUNCTION fa.fn_document_posted_fixed();

CREATE TRIGGER trg_adjustments_no_delete BEFORE DELETE ON fa.adjustments FOR EACH ROW EXECUTE FUNCTION fa.fn_block_change();
CREATE TRIGGER trg_transfers_frozen BEFORE UPDATE OR DELETE ON fa.transfers FOR EACH ROW EXECUTE FUNCTION fa.fn_block_change();
