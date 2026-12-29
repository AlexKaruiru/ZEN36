---
title: ZEN36 - Finance and accounting
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_fin
---

# What it is for

The books of the company: accounts, journals, customers, suppliers, bank, budgets and year-end. Every other module posts here, so there is one truth.

**Module code:** `fin`. **Works together with:** all modules that have to do with money.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Accountant | Enters invoices, bills, receipts, payments and journals | `accountant` |
| Finance manager | Approves, closes periods | `approver` |

# Set up once, in this order

1. **Currencies and rates**: the base currency first.
2. **Chart of accounts**.
3. **Fiscal periods** for the year.
4. **Tax codes**, for example VAT 16%.
5. **Bank accounts**, each with its ledger account.
6. **Posting rules**, only if other systems send entries.
7. **Customers** and **Suppliers**.

# Daily work

## Bill a customer and get paid

1. Customer invoices, New: customer, lines, tax code. Save.
2. Another person approves it. Only now is it in the ledger.
3. Receipts, New: choose the customer and tick the invoices that are paid.
4. Another person approves the receipt.

## Pay a supplier

1. Supplier bills, New, with the supplier's own invoice number.
2. After approval: Payments, New, and tick the bills.

## Reconcile the bank

1. Reconciliation: choose the bank account and import the statement (CSV or pasted).
2. Match automatically, then by hand what is left.
3. Enter charges and interest from the statement line itself.

## Close a month

1. Check the Trial balance and the list of what waits for approval.
2. Fiscal periods: close the month. Nothing can be posted into it any more.
3. A second person with the right to reopen can open it again; that is recorded.

# What the system makes sure of

- Debits equal credits on every journal; the database itself refuses anything else.
- A posted journal never changes. A mistake is reversed and entered again.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- The same supplier invoice number cannot be entered twice.
- A receipt cannot settle more than what is open.
- A customer's credit limit is checked on invoices.

# Papers, lists and reports

- Trial balance, profit and loss, balance sheet, budget against actual, aged receivables and payables, statements.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.
- Invoices, receipts and statements can be e-mailed once approved.

# Not there yet

- Last year or budget beside the figures, a cash-flow statement and cost centres.
- Withholding tax taken off a payment by itself, and payment runs.
- Bank accounts in a foreign currency.

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
