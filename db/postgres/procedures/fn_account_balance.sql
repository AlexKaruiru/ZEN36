-- OPTIONAL adapter example (plan.md §5): a database function for customers who want logic in SQL.
-- The app does not depend on it; the posting engine stays in application code.
-- Run after the Ledger migrations: psql -d zen36 -f db/postgres/procedures/fn_account_balance.sql
--
-- T-SQL notes:
--   * A FUNCTION returns a value or a table and can be used in SELECT (like a T-SQL function).
--     A PROCEDURE (CALL ...) can COMMIT inside; use it only for batch jobs.
--   * Parameters have no @. Prefix them (p_) so they never clash with column names.
--   * STABLE = reads data but doesn't change it (lets the planner optimise).

CREATE OR REPLACE FUNCTION ledger.fn_account_balance(p_account_code text, p_as_of date DEFAULT current_date)
RETURNS numeric(19,4)
LANGUAGE sql
STABLE
AS $$
    SELECT CASE WHEN a.type IN ('Asset', 'Expense')
                THEN COALESCE(SUM(l.debit - l.credit), 0)
                ELSE COALESCE(SUM(l.credit - l.debit), 0)
           END
      FROM ledger.accounts a
      LEFT JOIN (ledger.journal_lines l
                 JOIN ledger.journal_entries e ON e.id = l.journal_entry_id AND e.entry_date <= p_as_of)
             ON l.account_id = a.id
     WHERE a.code = p_account_code
     GROUP BY a.type;
$$;

-- Usage: SELECT ledger.fn_account_balance('1000');
--        SELECT ledger.fn_account_balance('1000', DATE '2026-12-31');
