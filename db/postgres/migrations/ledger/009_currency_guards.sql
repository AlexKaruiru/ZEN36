-- Currency guards (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) Code, decimal places and the base flag never change: amounts and rates were stored against them.
CREATE OR REPLACE FUNCTION ledger.fn_currency_terms_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.decimal_places <> OLD.decimal_places OR NEW.is_base <> OLD.is_base THEN
        RAISE EXCEPTION 'Currency % code, decimal places and base flag cannot change', OLD.code
            USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.is_base AND NOT NEW.is_active THEN
        RAISE EXCEPTION 'Base currency % cannot be deactivated', OLD.code
            USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_currencies_terms_fixed
    BEFORE UPDATE ON ledger.currencies
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_currency_terms_fixed();

-- 2) A rate's currency and date never change (correct the rate, or add another date).
CREATE OR REPLACE FUNCTION ledger.fn_exchange_rate_key_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.currency_code <> OLD.currency_code OR NEW.rate_date <> OLD.rate_date THEN
        RAISE EXCEPTION 'Exchange rate % % currency and date cannot change', OLD.currency_code, OLD.rate_date
            USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_exchange_rates_key_fixed
    BEFORE UPDATE ON ledger.exchange_rates
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_exchange_rate_key_fixed();

-- 3) Never deleted (reuses the generic blocker from 002_guards.sql).
CREATE TRIGGER trg_currencies_no_delete
    BEFORE DELETE ON ledger.currencies
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_exchange_rates_no_delete
    BEFORE DELETE ON ledger.exchange_rates
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
