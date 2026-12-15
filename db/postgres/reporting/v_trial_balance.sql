-- Trial balance per account: total debits, total credits and the balance on the account's normal side.
-- Run after the Ledger migrations: psql -d zen36 -f db/postgres/reporting/v_trial_balance.sql
-- Reports read views in the reporting schema, never module tables directly.
-- T-SQL note: CREATE OR REPLACE VIEW is like CREATE OR ALTER VIEW; columns can only be added at the end.

CREATE OR REPLACE VIEW reporting.v_trial_balance AS
SELECT a.id                          AS account_id,
       a.code                        AS account_code,
       a.name                        AS account_name,
       a.type                        AS account_type,
       COALESCE(SUM(l.debit), 0)     AS total_debit,
       COALESCE(SUM(l.credit), 0)    AS total_credit,
       CASE WHEN a.type IN ('Asset', 'Expense')
            THEN COALESCE(SUM(l.debit), 0) - COALESCE(SUM(l.credit), 0)
            ELSE COALESCE(SUM(l.credit), 0) - COALESCE(SUM(l.debit), 0)
       END                           AS balance
  FROM ledger.accounts a
  LEFT JOIN ledger.journal_lines l ON l.account_id = a.id
 GROUP BY a.id, a.code, a.name, a.type;

GRANT SELECT ON reporting.v_trial_balance TO zen36_reporting;

-- Check: the whole ledger balances when this returns 0.
-- SELECT SUM(total_debit) - SUM(total_credit) AS out_of_balance FROM reporting.v_trial_balance;
