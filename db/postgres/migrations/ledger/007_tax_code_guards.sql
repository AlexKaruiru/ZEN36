-- Tax code guards (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) Code, rate and accounts never change once created: documents keep pointing at the code they used.
--    A new rate means a new code and the old one deactivated. Name and is_active may change.
CREATE OR REPLACE FUNCTION ledger.fn_tax_code_terms_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code
       OR NEW.rate <> OLD.rate
       OR NEW.output_account_code IS DISTINCT FROM OLD.output_account_code
       OR NEW.input_account_code IS DISTINCT FROM OLD.input_account_code THEN
        RAISE EXCEPTION 'Tax code % code, rate and accounts cannot change', OLD.code
            USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_tax_codes_terms_fixed
    BEFORE UPDATE ON ledger.tax_codes
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_tax_code_terms_fixed();

-- 2) Tax codes are never deleted (reuses the generic blocker from 002_guards.sql).
CREATE TRIGGER trg_tax_codes_no_delete
    BEFORE DELETE ON ledger.tax_codes
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
