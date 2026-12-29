---
title: ZEN36 - Bank back-office
subtitle: Module guide
prepared_for: People who use or show this part of ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_Guide_bnk
---

# What it is for

For banks and SACCOs: who has access to the core banking system, and its daily totals in the ledger. It is not core banking.

**Module code:** `bnk`. **Works together with:** Finance, HR.

# Who uses it

| Person | Does | Demo user |
|---|---|---|
| Bank operations | Access requests, daily totals | `banking` |
| Manager | Approves | `approver` |

# Set up once, in this order

1. **Mapping**: job to core role, branch to core branch, core account to ledger account.

# Daily work

## Access for a colleague

1. Core banking access: compare with HR; people without a job but with access are shown.
2. Ask for access. Another person approves; it is sent to the core system.

## Daily totals

1. Daily GL totals: import the file of the day.
2. Choose the accounts that are missing.
3. Another person posts the day; one journal is made.

# What the system makes sure of

- Somebody who left HR shows up as access to be taken away.
- A day is posted once, and only when it balances.

# Papers, lists and reports

- Access list, differences with HR, days posted and missing.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

# Not there yet

- A live connection to a real core banking system: today a simulator answers.

> The full list of open points, with their numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
