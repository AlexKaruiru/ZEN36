-- Fiscal period guards: a second line of defence behind FiscalPeriodService and the posting engine.

-- 1) Periods never overlap. Built-in GiST support for date ranges; '[]' = both ends inclusive.
--    Also catches two concurrent creates that both passed the app's overlap check.
ALTER TABLE ledger.fiscal_periods
    ADD CONSTRAINT ex_fiscal_periods_no_overlap
    EXCLUDE USING gist (daterange(start_date, end_date, '[]') WITH &&);

ALTER TABLE ledger.fiscal_periods
    ADD CONSTRAINT ck_fiscal_periods_status CHECK (status IN ('Open', 'Closed'));

-- 2) No journal may be dated in a closed period (covers reversals and every module posting through Ledger).
--    The covering period is share-locked whatever its status: a close that is still uncommitted then waits
--    for this insert's transaction, so it can't slip a journal into a period that ends up Closed.
CREATE OR REPLACE FUNCTION ledger.fn_journal_entry_period_open() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_code   text;
    v_status text;
BEGIN
    SELECT p.code, p.status INTO v_code, v_status
      FROM ledger.fiscal_periods p
     WHERE NEW.entry_date BETWEEN p.start_date AND p.end_date
       FOR SHARE;

    IF FOUND AND v_status = 'Closed' THEN
        RAISE EXCEPTION 'Journal % is dated % in closed period %', NEW.number, NEW.entry_date, v_code
            USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_journal_entries_period_open
    BEFORE INSERT ON ledger.journal_entries
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_journal_entry_period_open();

-- 3) A period's dates never change once created (journals were judged against them). Create a new one instead.
CREATE OR REPLACE FUNCTION ledger.fn_fiscal_period_dates_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.start_date <> OLD.start_date OR NEW.end_date <> OLD.end_date THEN
        RAISE EXCEPTION 'Fiscal period % dates cannot change', OLD.code
            USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_fiscal_periods_dates_fixed
    BEFORE UPDATE ON ledger.fiscal_periods
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_fiscal_period_dates_fixed();

-- 4) Periods are never deleted (reuses the generic blocker from 002_guards.sql).
CREATE TRIGGER trg_fiscal_periods_no_delete
    BEFORE DELETE ON ledger.fiscal_periods
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
