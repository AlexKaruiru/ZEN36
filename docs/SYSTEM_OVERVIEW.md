---
title: ZEN36 - System overview
subtitle: What it is, how it is built and what each part does
prepared_for: Clients, partners and new team members
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_System_Overview
---

# 1. In one minute

ZEN36 is one system for the work of an organisation: money, stock, buying, selling, people, projects, documents and tax, with special parts for schools, hospitals and banks. Everybody works in the same place, everything that costs or brings money reaches the same books, and nobody can approve their own work.

A client gets only the modules they need, in the order they want, in their own colours.

# 2. Who it is for

- **Schools**: students, fees, exams, timetable, boarding, plus finance and staff.
- **Clinics and hospitals**: patients, laboratory, pharmacy, wards, billing and claims, plus stock and finance.
- **Shops, traders and service companies**: sales, tills, stock, projects, customers.
- **Banks and SACCOs**: the back office only (staff, purchasing, assets, access to the core system, daily totals). ZEN36 is not a core banking system.

# 3. The modules

Each has a chapter in the [user guide](USER_GUIDE.md).

| Module | In one line |
|---|---|
| Finance | Books, customers, suppliers, bank, budgets, year-end |
| Fixed assets | Register, depreciation, disposal |
| Inventory | Stock, value, batches with expiry dates, reorder list |
| Procurement | Order, receipt, supplier invoice, returns |
| Sales | Quote, order, delivery, invoice, returns |
| Point of sale | Tills, shifts, receipts |
| HR and payroll | People, leave, attendance, Kenyan payroll |
| CRM | Leads, pipeline, activities, tickets of customers |
| Projects | Time, costs, milestones, billing |
| Tax | Filing calendar, returns, certificates, eTIMS queue |
| Legal | Contracts, cases, obligations |
| Documents | Files with versions |
| Staff tickets | Requests between colleagues |
| Reporting | All reports, on a schedule too |
| Education | Students, fees, exams, timetable |
| Healthcare | Visit, laboratory, pharmacy, wards, claims |
| Bank back-office | Core access, daily totals |
| Users and settings | Sign-in, roles, settings, security |

# 4. How a day flows through it

1. The storekeeper receives goods that the buyer ordered. **Stock goes up**, and the books show that a bill is still to come.
2. The supplier's invoice is matched with what came in. **The debt is in the books.**
3. The shop sells some of it. **Stock goes down, income and cost are posted** when the shift is closed.
4. At the end of the month payroll is run. **Pay and taxes are in the same books**, and the tax calendar shows what to file.
5. The manager opens the profit and loss. Nobody typed anything twice.

# 5. What keeps it safe

- **Two people for what matters.** Who enters cannot approve; who corrects becomes the one who entered.
- **Posted means posted.** A mistake is reversed, never changed. The database refuses it too, not only the screens.
- **Permissions per action**, checked on the server on every request.
- **An audit log** with who, when, the old value and the new one.
- **Passwords** kept only as hashes; locked after wrong tries; short sessions.
- **Browser rules**: a page runs only our own scripts and cannot be shown inside another site.
- **Backups** with checksums, and a script that proves they can be restored.

# 6. How it is built

| Part | What | Why |
|---|---|---|
| Screens | Next.js, in the browser, on phone, tablet and computer | Nothing to install |
| Server | .NET **or** Java, the client chooses one | Both give the same answers |
| Contract | One OpenAPI description | Screens and other apps depend on it, not on a technology |
| Database | PostgreSQL, one schema per module | Open, proven, no licence fee |
| Reports and papers | PDF, Excel, CSV | Made in the browser from the figures shown |

A module speaks to another only through its published functions, never through its tables. So a module can be switched off, or replaced, without breaking the others.

# 7. What is honest to say today

- All modules are built and were tried in the browser with demo data; both servers pass their tests.
- **No client uses it yet**, and nobody has closed a full month in it.
- **The till fits a canteen or a small internal shop, not yet most retailers or supermarkets.** What is missing is in the [retail research](research/RETAIL_SUPERMARKET.md); the order for all sectors is in the [industry plan](INDUSTRY_PLAN.md).
- Waiting for others: live eTIMS and iTax (KRA), electronic SHA claims and certification, a real core banking system, a mailbox and an SMS provider.
- The gaps we know are written down one by one, and the [road to 80%](ROAD_TO_80.md) says in which order they are closed.
