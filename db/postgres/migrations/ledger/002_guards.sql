-- Ledger guards: a second line of defence behind the posting engine (which already enforces all of this).
-- T-SQL note: PostgreSQL triggers call a separate trigger FUNCTION; there is no inserted/deleted table,
-- you get NEW/OLD per row instead.

-- 1) Every journal must balance and have at least two lines. Checked once at COMMIT (DEFERRABLE
--    INITIALLY DEFERRED), after all of the journal's lines have been inserted.
CREATE OR REPLACE FUNCTION ledger.fn_check_journal_balanced() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    v_debit  numeric(19,4);
    v_credit numeric(19,4);
    v_lines  integer;
BEGIN
    SELECT COALESCE(SUM(debit), 0), COALESCE(SUM(credit), 0), COUNT(*)
      INTO v_debit, v_credit, v_lines
      FROM ledger.journal_lines
     WHERE journal_entry_id = NEW.journal_entry_id;

    IF v_lines < 2 OR v_debit <> v_credit THEN
        RAISE EXCEPTION 'Journal % is unbalanced (debit %, credit %, lines %)', NEW.journal_entry_id, v_debit, v_credit, v_lines
            USING ERRCODE = 'check_violation';
    END IF;

    RETURN NULL;
END $$;

CREATE CONSTRAINT TRIGGER trg_journal_lines_balanced
    AFTER INSERT ON ledger.journal_lines
    DEFERRABLE INITIALLY DEFERRED
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_check_journal_balanced();

-- 2) Posted lines are never updated or deleted, and journal headers are never deleted.
CREATE OR REPLACE FUNCTION ledger.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on %.% is not allowed: posted journals are reversed, never edited or deleted', TG_OP, TG_TABLE_SCHEMA, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

CREATE TRIGGER trg_journal_lines_immutable
    BEFORE UPDATE OR DELETE ON ledger.journal_lines
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_journal_entries_no_delete
    BEFORE DELETE ON ledger.journal_entries
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

-- 3) A journal header may only go Posted -> Reversed (with the reversing journal recorded) and get
--    its modified stamps. Everything that describes the posting itself is frozen.
CREATE OR REPLACE FUNCTION ledger.fn_journal_entry_update_guard() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number
       OR NEW.entry_date <> OLD.entry_date
       OR NEW.description <> OLD.description
       OR NEW.reference IS DISTINCT FROM OLD.reference
       OR NEW.source_module <> OLD.source_module
       OR NEW.created_by <> OLD.created_by
       OR NEW.created_at <> OLD.created_at
       OR NEW.reverses_journal_id IS DISTINCT FROM OLD.reverses_journal_id THEN
        RAISE EXCEPTION 'Journal % is posted: only its reversal status may change', OLD.number
            USING ERRCODE = 'restrict_violation';
    END IF;

    IF NEW.status <> OLD.status
       AND NOT (OLD.status = 'Posted' AND NEW.status = 'Reversed' AND NEW.reversed_by_journal_id IS NOT NULL) THEN
        RAISE EXCEPTION 'Journal % cannot go from % to %', OLD.number, OLD.status, NEW.status
            USING ERRCODE = 'restrict_violation';
    END IF;

    RETURN NEW;
END $$;

CREATE TRIGGER trg_journal_entries_update_guard
    BEFORE UPDATE ON ledger.journal_entries
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_journal_entry_update_guard();
