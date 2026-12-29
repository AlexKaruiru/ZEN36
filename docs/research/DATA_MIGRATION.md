---
title: ZEN36 - Moving a client from an old system
subtitle: How ready we are, how a move is done, and what we build
prepared_for: The ZEN36 team
classification: Internal
version: 1.0
date: 29 December 2026
output_name: ZEN36_Data_Migration
---

# 1. The short answer

**The ground is good, the tools are not there yet.** A client with little data can start today by typing it in or by a script that calls our API. A client with years of data in an old ERP cannot be moved comfortably yet: there is no import of lists from Excel, no tool that reads an old database, and no report that proves old and new agree.

| We have | We miss |
|---|---|
| One API for everything, with the same checks as the screens, so moved data cannot break the rules | A screen to import customers, suppliers, items, accounts, staff and students from Excel |
| Balanced journals only, so opening balances cannot be out of balance | Open invoices and bills of the old system without counting the income or cost twice |
| Fixed assets can start with the depreciation of the past | The same start for stock, leave days, pay of the year so far, fees |
| Bank statements and daily totals of a core banking system from a file | Readers for old databases (SQL Server, Oracle, MySQL, Access) |
| Keys for outside programs, so an import program has its own name and rights | A comparison old against new, signed by the client |
| The old system is never needed after the move: documents can go to the documents module | An archive of old history that one can search |

# 2. The rules

1. **Never write into our tables.** Everything goes through the same checks as a screen. Slower, but the result is right.
2. **Move what is open, not everything.** Lists, open items and balances on one day. The old history stays readable in an archive.
3. **One day for the change**, best the first day of a year or a quarter.
4. **Practise until it is boring.** At least two full trials on a copy with real data before the real day.
5. **It can be run again.** Every record remembers its number in the old system; a second run changes nothing twice.
6. **The client signs the figures**, not we: trial balance, who owes what, stock, assets and staff compared line by line.
7. **A way back.** The old system stays untouched and readable; a backup is taken before the real run.
8. **It is personal data.** Copies are encrypted, on a machine of the client where possible, and deleted after sign-off, with a record of it.

# 3. How a move goes

| Step | What | Who |
|---|---|---|
| 1. Look | What system, what database, how much, how dirty; what is really used | We |
| 2. Read | Copy the old tables as they are into a separate area, nothing changed | Tool |
| 3. Match | Old account 4001 is our 4000; "Nairobi Supplies" and "NRB SUPPLIES LTD" are one supplier | Client with our help; AI may suggest, a person decides |
| 4. Check | List what does not fit: no PIN, twice the same, dates in the future | Tool, client repairs |
| 5. Try | Into an empty copy of ZEN36, compare, repair, again | We and client |
| 6. Change | Old system closed, last read, load, compare, client signs, open | Everybody |
| 7. Look after | Both can be read for a while; the old one only for reading | Client |

**What moves, in this order:** company and branches, accounts, taxes, customers and suppliers, items and warehouses, staff, students or patients, then assets, stock, open invoices and bills, bank balances, the rest of the trial balance, and last the figures of the year so far.

# 4. Where it comes from

| Old system | How we read it | Remarks |
|---|---|---|
| Excel or paper | Our templates | The most common for small clients: **build first** |
| QuickBooks, Sage, Tally, Odoo and the like | Their own export to Excel or CSV into the same templates | One written recipe per product, made with the first client that has it |
| Own software on SQL Server, Oracle, MySQL, PostgreSQL | A reader per kind of database, read-only, with a list of which table is what | The client's permission in writing |
| Old kinds of database (Access, FoxPro, dBase) | First to CSV with the old program's own export or an ODBC driver | Watch letters like ñ and dates |
| Only screens and reports, no database access | Reports to Excel; what remains is typed | Say so early in the offer |

Files are the common form: every source becomes the same set of files, and only **one** import must be built and tested.

# 5. A small core banking system

This needs an honest talk before the offer. ZEN36 is the back office of a bank or a sacco: ledger, staff, purchases, assets, documents, tickets. **It has no members' accounts, deposits, loans, interest or tellers**, on purpose.

| What the client wants | Our answer |
|---|---|
| The back office moves, the core stays | **Fits today**: we take the daily totals of the core into our ledger, from a file |
| Back office and core move | Back office to ZEN36, members' accounts and loans to a core banking product; both connected |
| "One system for all" | Would be a new, large module with its own rules (SASRA, CBK), interest and end of day. **A business decision, not a feature**: only with a client who pays for it |

Moving deposits and loans asks for much more than an ERP: every account's balance, interest up to the day, loan schedules, guarantors, arrears in days, standing orders and dormant accounts, checked per member and not only in total.

# 6. What we build, in order

| No. | What | State |
|---|---|---|
| DM-01 | Templates and import from Excel or CSV for accounts, customers, suppliers, items, staff, students: check first, show what is wrong per row, then load everything or nothing | open, **first** |
| DM-02 | The old number on every imported record, so a run can be repeated | open |
| DM-03 | Opening balances: trial balance, open invoices and bills, stock, bank, assets, all against one "take-on" account that must end at zero | open |
| DM-04 | Take-on for staff: leave days, pay and tax of the year so far | open |
| DM-05 | The comparison old against new, printed and signed | open |
| DM-06 | A separate area for copied tables, with matching lists that are kept | open |
| DM-07 | Readers for SQL Server, MySQL and Oracle, read-only | open, with the first client who needs it |
| DM-08 | Archive of old history: search and print only | open |

DM-01 to DM-03 and DM-05 cover most small and middle-sized clients. They are part of the client's onboarding: after the company is set up, "bring your data" is the next step.
