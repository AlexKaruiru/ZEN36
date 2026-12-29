---
title: ZEN36 - The road to 80%
subtitle: Which gaps to close, in which order, and what each is worth
prepared_for: The ZEN36 team
classification: Internal
version: 1.0
date: 29 December 2026
output_name: ZEN36_Road_to_80
---

# 1. Where we start

The average over 24 areas is 70% (29 December 2026, rules of S24). To reach 80% the areas together need about 236 points: ten each. No area passes 80% on code alone: it must have run on PostgreSQL and been clicked through. Reasons to choose a gap are in the [benchmark](research/BENCHMARK.md).

Every step is done in .NET, Java and the frontend together, with a test in both backends, a trial in the browser and a new guide text.

# 2. Waves

| Wave | What | Gaps | Lifts |
|---|---|---|---|
| 1. Money is never lost | Rejected invoices free the visit, hours and returns; credit limit on orders; price tolerance | HM-01, PJ-01, SA-03, SA-11, PR-04, PR-07 | Healthcare, Projects, Sales, Procurement |
| 2. Sign-in like 2027 | Forgotten password, two-step sign-in, own sessions, changing a user's details | ID-01, ID-02, ID-03, UX-04 | Users |
| 3. Ready for a server | Deployment guide, backup and restore scripts tried, CI, dependency scan, browser tests | OP rows, benchmark 5 | Operations, Testing |
| 4. Stock like a real store | Item groups, units, batches with expiry, barcodes | IN-02, IN-03, IN-04, PS-01 | Inventory, Point of sale, Healthcare |
| 5. Books of 2027 | Last year and budget beside, IFRS 18 form, cash flow, reports of every module | GL-03 to GL-05, RP-01, RP-10 | Ledger, Reporting |
| 6. Pay and withhold | Withholding on supplier payments, payment runs, salary bank file, loans, KRA files | AP-02, AP-03, HR-06, HR-09, HR-11, TX-03, TX-05 | Payables, HR, Tax, Cash and bank |
| 7. Buying and selling complete | Requisitions and quotations, deposits, reserved stock, customer from CRM | PR-01, PR-02, SA-05, SA-06, CR-05, CR-06 | Procurement, Sales, CRM |
| 8. Schools and hospitals | CBE levels, bulk report cards, balances; deposits, drug chart, ICD-11 | ED-01, ED-10, ED-11, ED-15, HM-11, HM-14, HM-21 | Education, Healthcare |
| 9. The rest | Folder permissions, attachments everywhere, maintenance, project costs, connected apps | DM-01, DM-14, FA-03, FA-04, PJ-08, OA-01, OA-03 | Documents, Assets, Projects |

# 3. Targets

| Area | Now | After the waves | Needs someone outside for more |
|---|---|---|---|
| Ledger, periods, budgets, year-end | 78 | 84 | an accountant checks a year-end |
| Receivables and payables | 78 | 84 | - |
| Cash and bank | 75 | 81 | statement files of real banks |
| Fixed assets | 75 | 81 | - |
| Inventory | 68 | 81 | - |
| Procurement | 72 | 82 | - |
| Sales | 74 | 83 | - |
| Point of sale | 62 | 76 | fiscal device |
| HR, leave, attendance, payroll | 77 | 83 | an accountant checks a month |
| Tax | 64 | 75 | KRA: live eTIMS and iTax |
| CRM | 68 | 80 | - |
| Documents | 70 | 80 | - |
| Legal | 75 | 81 | - |
| Projects | 72 | 81 | - |
| Healthcare | 60 | 74 | SHA certificate, insurers |
| Education | 70 | 81 | - |
| Bank back-office | 62 | 68 | a real core banking system |
| Staff tickets | 80 | 83 | - |
| Reporting | 65 | 80 | - |
| Users, sign-in, settings | 75 | 84 | - |
| Printing, mail, notifications | 72 | 80 | a mail password, an SMS provider |
| Screens and use | 85 | 87 | - |
| Testing and quality | 72 | 82 | - |
| Operations | 35 | 74 | a server |
| **Average** | **70** | **80** | |

> Point of sale, tax, healthcare, the bank back-office and operations stay under 80% until someone outside has played their part. The average passes 80% because the others do.
