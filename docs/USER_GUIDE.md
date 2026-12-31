---
title: ZEN36 - User guide
subtitle: One guide for every module
prepared_for: People who use or show ZEN36
classification: For clients and staff
version: 1.0
date: 29 December 2026
output_name: ZEN36_User_Guide
---

# Before you begin

ZEN36 is one system made of modules. You see only the modules your organisation uses and the screens your role allows. Each chapter below stands on its own: what the module is for, who uses it, what to set up once, the daily work step by step, what the system makes sure of, and what is not there yet.

Three things are the same everywhere:

- **Two people.** Whoever enters something cannot approve it. Until it is approved it does not count.
- **Posted stays posted.** A mistake is reversed or credited, never changed.
- **Papers.** Lists and papers can be previewed and downloaded as PDF, Excel or CSV.

> Demo users have the password 123456 and exist only on test systems.

# Chapters

1. Users, roles and settings
2. Finance and accounting
3. Fixed assets
4. Inventory
5. Procurement
6. Sales
7. Point of sale
8. HR and payroll
9. CRM
10. Projects and job costing
11. Tax (Kenya)
12. Legal
13. Documents
14. Staff tickets
15. Reporting
16. Education
17. Healthcare
18. Bank back-office

# 1. Users, roles and settings

## What it is for

Who may sign in, what each person may see and do, and how the system behaves for this client.

**Module code:** `core`. **Works together with:** every module.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Administrator | Users, roles, settings | `admin` |
| Second administrator | Approves the changes of the first | `approver` or a second administrator |

## Set up once, in this order

1. **Organisation**: the company's name, logo and KRA PIN (they appear on every paper), then branches and departments. The name and logo also show in the menu, on the sign-in page and on the browser tab. Pick the colour of the screens there too: everyone sees it who has not picked their own.
2. **Roles**: tick the permissions. A role is what a job needs, not a person.
3. **Users**: add each person with one or more roles; they change the first password themselves.
4. **System settings**: what each module needs, such as accounts, limits and approval rules, and the company's **time zone**, which decides what day it is.
5. **Connected apps**, if another system works with ZEN36.

## Daily work

### A new colleague

1. Users, New user: name, sign-in name, e-mail and roles.
2. Somebody else approves the user.
3. Give the first password in person or by phone. It must be changed at the first sign-in.

### Somebody leaves

1. Open the user and choose Disable. All sessions end.
2. The history keeps their name.

### Another system should work with ZEN36

1. Make a role with only what that system needs. Never use a person's role.
2. Connected apps, Connect an app: name, code, role and, if known, the addresses it calls from.
3. Somebody else approves it.
4. Make a key and give it to the makers of that system in a safe way. **It is shown once.**
5. Before the key ends, make the next one; withdraw the old one when the system uses the new one.

If something looks wrong, choose Switch off: all its keys stop at once. Its work is recorded as `app:` and its code.

### Another system should send us its new customers or items

For accounts, customers, suppliers, items, staff and students. The app must be connected first, with a role that may add to that list.

1. Open the connected app, Incoming webhooks, Add a webhook.
2. Choose the list and paste an example of what the other system sends. Most fields are found by themselves.
3. For what the other system does not send, such as the receivable account, type a fixed value.
4. Choose Try the example. It shows the records as they would be saved, and what is wrong. Nothing is saved.
5. Save, then give the makers of the other system the address shown and the key of the app.

What comes in is listed on the webhook. A refused message waits there with its reason: remove the cause and choose Try again, or Dismiss. All records of a message are saved, or none; the same message never saves twice.

### Bring in a list from Excel

For accounts, customers, suppliers, items, staff and students, for example when you start with ZEN36.

1. Open the list and choose Import. Download the template, or use your own file: common headings such as "Customer No." or "KRA PIN" are understood. Excel (.xlsx) and CSV work, up to 2,000 rows at a time.
2. Choose the file. The screen shows what was read and which columns are not used.
3. Under "The same for everyone", type what your file does not have, such as the currency or the receivable account.
4. Choose Check. Every row goes through the same rules as the form. What is wrong is listed with its row in your file. Correct the file and choose it again.
5. Choose Import. All rows are saved, or none.

Bring in the accounts first, then what uses them. The school needs its grades and classes before the students.

### Somebody forgot the password

1. Open the user, Reset password.
2. Pass on the temporary password shown; the user must choose a new one at the next sign-in.

## What the system makes sure of

- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- Three wrong passwords lock the user (setting).
- Passwords are kept as hashes only and cannot be read by anybody.
- A session ends after 30 idle minutes (setting).
- Every change is written to an audit log with the old and the new value.
- A connected app never approves, closes a period or manages users and settings, whatever its role says.
- A setting that matters is approved by a second person before it counts.

## Papers, lists and reports

- Security events: sign-ins, refusals, locks and resets, by person and period.
- Sent emails: what was sent, to whom, and what failed.

## Not there yet

- A "forgot password" link by e-mail and two-step sign-in.
- Changing the name or e-mail address of an existing user.

# 2. Finance and accounting

## What it is for

The books of the company: accounts, journals, customers, suppliers, bank, budgets and year-end. Every other module posts here, so there is one truth.

**Module code:** `fin`. **Works together with:** all modules that have to do with money.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Accountant | Enters invoices, bills, receipts, payments and journals | `accountant` |
| Finance manager | Approves, closes periods | `approver` |

## Set up once, in this order

1. **Currencies and rates**: the base currency first.
2. **Chart of accounts**.
3. **Fiscal periods** for the year.
4. **Tax codes**, for example VAT 16%.
5. **Bank accounts**, each with its ledger account.
6. **Posting rules**, only if other systems send entries.
7. **Customers** and **Suppliers**.

## Daily work

### Bill a customer and get paid

1. Customer invoices, New: customer, lines, tax code. Save.
2. Another person approves it. Only now is it in the ledger.
3. Receipts, New: choose the customer and tick the invoices that are paid.
4. Another person approves the receipt.

### Pay a supplier

1. Supplier bills, New, with the supplier's own invoice number.
2. After approval: Payments, New, and tick the bills.

### Reconcile the bank

1. Reconciliation: choose the bank account and import the statement (CSV or pasted).
2. Match automatically, then by hand what is left.
3. Enter charges and interest from the statement line itself.

### Close a month

1. Check the Trial balance and the list of what waits for approval.
2. Fiscal periods: close the month. Nothing can be posted into it any more.
3. A second person with the right to reopen can open it again; that is recorded.

## What the system makes sure of

- Debits equal credits on every journal; the database itself refuses anything else.
- A posted journal never changes. A mistake is reversed and entered again.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- The same supplier invoice number cannot be entered twice.
- A receipt cannot settle more than what is open.
- A customer's credit limit is checked on invoices entered here, and on sales orders when they are approved.

## Papers, lists and reports

- Trial balance, profit and loss, balance sheet, budget against actual, aged receivables and payables, statements.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.
- Invoices, receipts and statements can be e-mailed once approved.

## Not there yet

- Last year or budget beside the figures, a cash-flow statement and cost centres.
- Withholding tax taken off a payment by itself, and payment runs.
- Bank accounts in a foreign currency.

# 3. Fixed assets

## What it is for

What the company owns, what it is worth today, and the monthly depreciation.

**Module code:** `fa`. **Works together with:** Finance.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Accountant | Registers, runs depreciation | `accountant` |
| Finance manager | Approves | `approver` |

## Set up once, in this order

1. **Asset categories**: method, life and the ledger accounts.
2. **Assets** from the old register: enter cost and what was written off already.

## Daily work

### Buy an asset

1. Assets, New: category, cost, date, place and who has it.
2. After approval it is in the ledger.

### Each month

1. Depreciation runs, New: choose the month and look at the preview.
2. Another person approves; the journal is made.

### Sell or scrap

1. Disposals, New: asset, date, amount received.
2. The gain or loss is worked out and posted.

## What the system makes sure of

- Months are depreciated in order, each once.
- An asset never goes below its remaining value.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.

## Papers, lists and reports

- Register with cost, depreciation and book value; depreciation still to come per asset.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Part of a month, selling part of an asset, maintenance plans.

# 4. Inventory

## What it is for

What is in which store, what it cost and when to order again.

**Module code:** `inv`. **Works together with:** Finance; Procurement, Sales, Point of sale and Healthcare use its stock.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Storekeeper | Receives, issues, moves, counts | `store` |
| Manager | Approves stock documents | `approver` |

## Set up once, in this order

1. **Warehouses**, for example Main, Shop, Pharmacy.
2. **Item groups**, for example Drinks or Baby clothes. The till shows a button for each.
3. **Items**: code, unit, accounts and the level to order again at. Many at once: Import.
4. On the item, **Change price and packs**: group, selling price, tax, barcodes, and packs such as a crate of 24 with its own price and barcode.
5. **Keep in batches with an expiry date**: on the item, for food, medicine and cosmetics. Turn it on before there is stock.
6. Opening stock: a stock document of the kind Receive.

## Daily work

### Move goods

1. Stock documents, New: receive, issue, move or count.
2. Another person approves. Quantity and value change at that moment.

### Send goods to another warehouse or branch

1. Stock documents, New, Move stock. At **They arrive** choose "Later, by lorry or courier". Put the lorry's number in the reference.
2. Another person approves. The goods leave the first warehouse and are on the way: nobody can sell or issue them.
3. When the lorry comes: **Goods on the way**, open the transfer. Enter what came in and what is missing or broken; "Everything came in" fills it in for you.
4. Another person approves the arrival. What came in goes into the warehouse, and what is missing is written off.
5. What you do not enter stays on the way, for the next lorry.
6. Refused goods: choose "Back to" the warehouse they came from.

### Offers to customers

1. Offers, New. Give the name that customers read on the receipt, and choose the kind: a percentage off, an amount off, several for one price (3 for 100), or buy some and get more (buy 2, get 1 free).
2. Choose what it is for: items, whole groups, or everything. Then the first and last day and, if you like, certain days of the week and hours.
3. Another person approves. From the first day on the till takes it off by itself.
4. A mistake: Stop. It ends at once, without approval, and does not come back; make a new one.
5. A correction waits for approval again, and the offer does not run until then.

### Batches and expiry dates

1. When goods come in, enter the batch number and expiry date from the box. Two batches in one delivery: Add batch. The one left without a quantity is the rest.
2. When goods go out, what expires first goes first. To take a certain batch, such as an expired one to throw away: Choose the batches.
3. Batches and expiry: what has expired and what expires within 30, 60 or 90 days, with its value.
4. A recall: click the batch. It shows the supplier it came from and every customer it went to.

### Count the store

1. Stock documents, New, Count: enter what is really there. An item in batches: List the batches, and enter each.
2. The difference is posted after approval.

### See what to order

1. Reorder list: items under their level, per warehouse.

## What the system makes sure of

- Stock never goes below zero.
- Value follows the average cost; the ledger moves with the stock.
- Expired goods are not received and no longer count as stock to sell. The system cannot see which packet the cashier hands over, so take expired goods off the shelf.
- One batch has one expiry date, for good.
- A barcode belongs to one item or one pack only, and is never the code of another item.
- Stock is always counted in the unit of the item, also when a crate is sold.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- A refused posting is kept with its reason and can be posted again.

## Papers, lists and reports

- Stock balances per warehouse and a stock card per item.
- Batches and expiry, and the history of one batch.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Serial numbers; buying and counting in packs; accounts that come from the group.

# 5. Procurement

## What it is for

From an order to a supplier to a bill that matches what really came in.

**Module code:** `proc`. **Works together with:** Finance, Inventory.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Purchasing officer | Orders and invoices | `buyer` |
| Storekeeper | Goods receipts | `store` |
| Manager | Approves | `approver` |

## Set up once, in this order

1. **Suppliers** in Finance.
2. **Items** and **Warehouses** in Inventory.
3. The account for goods received but not invoiced (System settings). For importers also the two accounts for landed costs.

## Daily work

### Order to bill

1. Purchase orders, New: supplier, items, prices. Another person approves.
2. Send the order as PDF or by e-mail.
3. Goods receipts, New: enter what came in, all or a part, with batch numbers for items kept in batches. Stock goes up.
4. Supplier invoices, New: matched with what came in at the order price; it becomes a supplier bill.

### Order in another currency

1. Order from a supplier whose currency is, for example, US dollar. Prices are in dollars.
2. The goods come into stock at the approved exchange rate of the day of the receipt; the receipt shows the rate and the cost in stock. Without a rate the receipt is refused: enter one in Finance, Currencies.
3. The bill follows its own day's rate. The difference is booked as an exchange gain or loss by itself.

### Goods from abroad: the shipment

1. Shipments, New (or **Start a shipment** on the purchase order): choose the orders that come together. Fill in what you know; the rest can come later.
2. Keep it up to date: when the goods left, when they arrive, which papers are in. The list shows what is late and which papers are missing.
3. Enter the day the **free days end**. The person who keeps the file is reminded three days before, on the day, and when it is late, until the goods are cleared.
4. Enter the costs you expect: freight, duty, clearing.
5. Receiving goods of such an order puts the shipment on the receipt by itself.
6. When the bills are in, choose **Add freight or duty** on the shipment. It starts with its goods and the costs you expected; correct them to the real amounts.
7. The shipment shows expected against real costs, and what one of each item really cost. Close it when everything is in; it can be opened again for a late bill.

A shipment books nothing by itself.

### Add freight, duty and clearing

1. Open the goods receipt and choose **Add freight or duty**, or open Landed costs, New. More receipts of the same shipment can be added.
2. Enter each cost and how it is shared: by value, quantity or weight, or only for one item. Leave out VAT that you claim back.
3. **Show the shares** tells what each item will cost. Save; another person approves.
4. What is still in stock becomes dearer. The part for goods already sold is booked as a cost at once.
5. Enter the bill of the carrier or agent in Finance, Payables, against the account set under System settings (Landed costs, not billed yet).

To share by weight, give the item its weight in Inventory.

### Send goods back

1. Returns to suppliers, New: choose the receipt and the quantity.
2. Stock goes down and a debit note is made.

## What the system makes sure of

- Nobody can receive more than was ordered, or bill more than was received.
- The costs of one shipment go only to the goods that came with it.
- Two people on one shipment do not undo each other: the second is asked to load it again.
- The buyer needs no access to the ledger or the stock.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.

## Papers, lists and reports

- Orders still to receive, late, or received but not invoiced.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Requests from staff for goods, quotations from several suppliers, a tolerance for small price differences.

# 6. Sales

## What it is for

From a quote to an order, a delivery and an invoice.

**Module code:** `sales`. **Works together with:** Finance, Inventory.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Salesperson | Quotes and orders | `salesmanager` |
| Storekeeper | Deliveries | `store` |
| Manager | Approves | `approver` |

## Set up once, in this order

1. **Customers** in Finance.
2. **Price lists**, prices per customer and discounts.
3. The account for cost of sales (System settings).

## Daily work

### Quote to invoice

1. Quotes, New: customer and items; the price comes from the list. **Take off the offers of the day** also gives the customer the offers that run on the date of the quote; the line names the offer.
2. Accepted? Make the order from the quote.
3. Another person approves the order. The order shows what the customer owes and which goods are not free yet.
4. Deliveries, New: all or a part; stock goes down.
5. Sales invoices: made from the deliveries; it goes to receivables.

### Goods come back

1. Returns from customers, New: choose the delivery.
2. Stock goes up and a credit note is made.

## What the system makes sure of

- Only delivered goods are invoiced, each once.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.
- The order keeps the price of the day it was made.
- An offer comes off only where the customer would pay the usual price: a price that was typed or bargained gets no second discount. Offers with hours are for the till only.
- An order made from a quote keeps the offer that was quoted, also when the offer has ended since.
- An order over the customer's credit limit, or for a customer who pays too late, cannot be approved. Someone with the right "Customer credit: Allow over the limit" can approve it with a reason, which stays on the order.
- Stock is kept for approved orders: approved first, served first.
- All three rules are in System settings: check credit, days an invoice may be late, keep stock.

## Papers, lists and reports

- Orders still to deliver, late, or delivered but not invoiced.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Deposits and pro-forma invoices.
- A till sale, a manual issue or a transfer can still take stock that is reserved for an order.

# 7. Point of sale

## What it is for

A till for a shop, canteen or pharmacy counter.

**Module code:** `pos`. **Works together with:** Finance, Inventory.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Cashier | Sells, opens and closes the shift | `cashier` |
| Manager | Voids, looks at all shifts | `approver` |

## Set up once, in this order

1. **Tills**, each with its warehouse.
2. **Payment methods**, for example Cash and M-Pesa, each with its account.
3. The accounts for revenue, cost and cash differences (System settings).

## Daily work

### A day at the till

1. Sell: open a shift with the cash that is in the drawer.
2. Tap, search or scan items. A scanned crate is sold as a crate; on the line you can switch between single and pack. Choose how it is paid; several ways together are possible.
3. Give the change shown, print the receipt.
4. A customer forgot something? **Hold** sets the basket aside, with a note such as "red jacket", and you serve the next one. **Held sales** brings it back, at this till or another one of the same shop, at the prices of that moment. **Discard** it when the customer left.
5. At the end: close the shift and count the cash. Only then does the system show the difference.
6. No time to count, and the next cashier is waiting? **Count later** frees the till at once. Take the drawer along; the shift stands under Shifts, "To count", until you count it.

## What the system makes sure of

- A cashier sees and closes only their own shift.
- A cashier sees no totals of the shift before the drawer is counted; only someone who may see every shift does.
- A held sale is no sale: no receipt, no stock, no money. Only one till can take it back, and who held or discarded it stays on record.
- A scan sells only the item with exactly that code. An unknown code sounds a tone and adds nothing.
- An item with a fixed price is sold at that price. Only people with the right "Point of sale, Prices, Change" can sell at another, and the receipt line keeps the fixed price beside it.
- Offers come off by themselves, before tax. Each line gets one offer, the one that saves most. A line whose price the cashier changed gets none.
- The receipt shows the offer and what the customer saved, and keeps it when the offer changes later.
- Every receipt of a closed shift goes into the VAT return and the eTIMS queue, on the day it was sold.
- Stock and ledger are posted when the shift is closed, on the day its selling ended, also when the drawer is counted the next morning.

## Papers, lists and reports

- Shift report with sales per payment method and the difference; receipts.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Selling without a connection, price lists, refunds after the shift is closed.
- M-Pesa is noted as a way of paying; it is not checked with Safaricom.

# 8. HR and payroll

## What it is for

People, leave, attendance and pay, with the Kenyan deductions.

**Module code:** `hr`. **Works together with:** Finance.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| HR officer | Employees, leave, payroll | `hrofficer` |
| Manager | Approves payroll | `approver` |
| Everyone | Own leave and attendance | any user linked to an employee |

## Set up once, in this order

1. **Pay items**: basic pay, allowances, PAYE, NSSF, SHIF, housing levy, each with dated rates.
2. **Leave and attendance set-up**: kinds of leave, days, public holidays, ways of clocking in.
3. **Employees**: job, department, pay and tax numbers.

## Daily work

### Take leave

1. My leave, New: kind, dates, half or quarter days. The balance is shown.
2. The manager approves; the calendar and the balance change.

### Pay the staff

1. Payroll runs, New: choose the month and look at the preview per person.
2. Another person approves; journals and payslips are made.
3. Payroll returns: the monthly lists for KRA, NSSF, SHA and housing levy.

### Contracts

1. Contracts, New contract: person, kind, first and last day, and when probation ends. A permanent contract has no last day.
2. On the page of the person: **Probation passed**, **Change contract**, or **Renew or new terms**. A renewal takes over from its first day; the older contracts stay as history.
3. HR is reminded 30 days before a contract or a probation ends (setting).
4. A contract that ended does not stop the pay by itself. The list "Ended, still working" shows who works on without one: renew it, or **Enter leaving**.
5. **Templates** (a tab on the Contracts screen): upload the company's contract form once, with its letterhead, stamp or watermark. Download it for each new contract.
6. When it is signed, scan it: on the page of the person, **Add signed copy**, and choose the contract. The list "Without a signed copy" shows what is missing. Only who may see staff records sees these papers.

### Suspend somebody

1. Suspensions, Suspend somebody: from when, why, what part of the pay they keep, and whether they may still sign in.
2. Meanwhile they cannot clock in, are not counted absent, and payroll pays only that part of those days.
3. **End suspension** with the last day and the outcome. Dismissed: enter the leaving from the same page. Nothing found: the page says how much was kept back; pay it with a pay item for one month.

### Somebody leaves

Nobody is ever deleted: the record stays, with its payslips.

1. Leaving, New: last day and notice.
2. Tick what was given back. The final pay takes off what was not.
3. From the day after the last day their user cannot sign in any more (setting).

### Somebody comes back

On the page of whoever left: **Hire again**, with a new staff number. Tax numbers, phone and user come along; both records show each other.

## What the system makes sure of

- Rates are data with a date: a new rate counts from its month, and old months stay as they were.
- Joiners and leavers are paid for their days (setting).
- What a leaver did not give back is taken only until all deductions reach two thirds of the pay (setting).
- Nobody can change their own contract or suspension.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.

## Papers, lists and reports

- Payslips, payroll register, monthly returns with schedules, the yearly tax card P9.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- The payment file for the bank, staff loans, files in the exact format of KRA.
- **An accountant has not yet checked a full month.** Say so before a client uses it for real.

# 9. CRM

## What it is for

From a first contact to a customer.

**Module code:** `crm`. **Works together with:** Core; customers are linked to Finance.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Salesperson | Own leads and opportunities | `sales` |
| Sales manager | Everyone's | `salesmanager` |

## Set up once, in this order

1. The hours within which a ticket must be solved (System settings).

## Daily work

### Win a customer

1. Leads, New: who, from where.
2. Talked to them and it is serious? Convert the lead to an account with an opportunity.
3. Plan calls and meetings in Activities.
4. Move the opportunity along in the Pipeline until won or lost.

### Help a customer

1. Tickets, New: what is wrong and how urgent.
2. Solve it before the time shown runs out.

## What the system makes sure of

- A salesperson sees only their own opportunities.
- A ticket past its time is marked.

## Papers, lists and reports

- Pipeline by step and value.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- A customer or a sales order made straight from a won opportunity.

# 10. Projects and job costing

## What it is for

What a project costs, what it brings and what can be billed.

**Module code:** `prj`. **Works together with:** Finance.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Project manager | Plan, team, costs, approves time | `manager` |
| Team member | Writes own time | `member` |
| Accountant | Bills | `accountant` |

## Set up once, in this order

1. **All projects**, New: customer, how it is billed, income account.
2. Tasks with budget, and the team with cost and bill rates.
3. Milestones, for a fixed price.

## Daily work

### Hours to invoice

1. Time: each person writes the hours per task and submits them.
2. Approvals: the project manager approves.
3. Billing: choose the project and the last day, look at the preview, create the invoice.

### The invoice was rejected

1. Billing, open the project. The invoice shows Rejected.
2. Bill again: its hours, costs or milestone are free. Correct them and create a new invoice.

## What the system makes sure of

- Nobody approves their own time.
- Hours and costs are billed once.
- A project is closed only when everything is billed and every invoice is approved.
- Team members do not see rates.

## Papers, lists and reports

- Budget against actual, work not billed yet, hours per person.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Costs that come in from purchases and stock by themselves, expense claims.

# 11. Tax (Kenya)

## What it is for

What must be filed, when, and with which figures.

**Module code:** `tax`. **Works together with:** Finance, HR.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Accountant | Prepares | `accountant` |
| Finance manager | Files and approves | `approver` |

## Set up once, in this order

1. The company's KRA PIN.
2. Which taxes the company files, and from which month.

## Daily work

### File VAT

1. Filing calendar: what is due and what is late.
2. Returns: prepare the month; open the invoices behind each figure.
3. File it on iTax, then enter the acknowledgement number here.
4. Pay, and enter the payment.

## What the system makes sure of

- A return whose books changed after it was prepared must be prepared again.
- Payroll taxes start from what payroll worked out.

## Papers, lists and reports

- VAT return with its invoices, withholding certificates, the eTIMS queue.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- **eTIMS is not live.** The queue and a simulator work; the connection needs KRA's approval.
- iTax upload files.

# 12. Legal

## What it is for

Contracts, court cases and obligations, with reminders in time.

**Module code:** `legal`. **Works together with:** Finance; files are kept in Documents.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Legal officer | Everything except approvals | `legal` |
| Manager | Approves contracts | `approver` |

## Set up once, in this order

1. The account for lawyers' fees and the days before a reminder (System settings).

## Daily work

### A contract

1. Contracts, New: party, dates, value, notice days, file.
2. Another person approves.
3. Reminders shows it before the notice day passes.

### A case

1. Cases, New: court, lawyer, next hearing.
2. Enter lawyers' fees; they become a supplier bill.

## What the system makes sure of

- A contract that renews by itself stays in the reminders until its renewal is recorded.
- Whoever enters something cannot approve it. A correction makes the corrector the maker.

## Papers, lists and reports

- Contracts by end date, cases by next hearing.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Templates and amendments of contracts.

# 13. Documents

## What it is for

One safe place for files, with versions.

**Module code:** `edms`. **Works together with:** every module that has files.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Everyone with the permission | Adds, finds, reads | `legal`, `admin` |

## Set up once, in this order

1. A folder on the server for the files (`Edms:StoragePath`), included in the backup.
2. Folders.

## Daily work

### Keep a document

1. Documents, choose a folder, Upload; add tags.
2. A new version goes on the same document; the old ones stay.

### Attach to a record

1. On an asset, contract, case or student: Files, Upload.

## What the system makes sure of

- The type of a file is checked from its content.
- A document on legal hold cannot be archived or removed.
- A date until which it must be kept is respected.

## Papers, lists and reports

- Search by name, tag and folder.

## Not there yet

- Permissions per folder, attachments on every module, reading text from scans.

# 14. Staff tickets

## What it is for

Requests between colleagues, with a deadline and somebody responsible.

**Module code:** `desk`. **Works together with:** Core.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Everyone | Makes and solves tickets | any demo user |
| Ticket manager | Set-up, performance | `manager`, `admin` |

## Set up once, in this order

1. **Ticket set-up**: categories with who is responsible, hours per severity, working hours, closed days.
2. The names and order of the stages.

## Daily work

### Ask for something

1. Tickets, New: category, severity, what is needed; add pictures or a video.
2. It goes to the person of that category.
3. They solve it; you confirm, or open it again.

## What the system makes sure of

- Time limits count working hours only.
- A late ticket goes to the person named for its category.
- Only the people of a ticket see it.

## Papers, lists and reports

- Ticket performance: solved, late, reopened, per person.

## Not there yet

- Search in the text of tickets, teams.

# 15. Reporting

## What it is for

All reports in one catalogue, now or on a schedule.

**Module code:** `rpt`. **Works together with:** the modules whose reports it shows.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Managers, accountants | Run, download, schedule | `accountant`, `approver` |

## Set up once, in this order

1. Nothing: each module brings its own reports.

## Daily work

### Run a report

1. Report catalogue: choose, fill in the period, Run.
2. Preview, then PDF, Excel or CSV.

### Every Monday at eight

1. Scheduled reports, New: report, period that moves along, day and time.
2. The result waits under Report runs.

## What the system makes sure of

- A report shows only what its owner may see, also on a schedule.
- A schedule stops when its owner may not sign in any more.

## Papers, lists and reports

- Reports of finance, tax, projects, banking, staff tickets, school and hospital.

## Not there yet

- Sending a report by e-mail, and reports of the other modules in the catalogue.
- A report designer.

# 16. Education

## What it is for

A school from admission to report card and fees.

**Module code:** `edu`. **Works together with:** Finance (fees are invoices).

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| School administrator | Everything in the school | `school` |
| Teacher | Marks and attendance of own classes | `teacher` |

## Set up once, in this order

1. **School set-up**: year and terms, grades, streams, subjects, teachers.
2. Grading scale.
3. Fee items per grade.
4. **Students**: admit them into a stream.

## Daily work

### Fees

1. Fees: set the amounts per grade and term, or copy last term's with an increase.
2. Bill the term. Each student gets an invoice in receivables.
3. Bursaries are taken off.

### Exams

1. Exams, New: term and subjects.
2. Teachers enter the marks on their sheets.
3. Publish; then Results and slips: merit list and report cards.

### Every morning

1. Attendance: the class teacher marks who is away.

### Timetable

1. Let the system propose a week, move lessons by hand, publish.

## What the system makes sure of

- A teacher enters marks only for own subjects.
- Results are seen by others only after they are published.
- A term is billed once per student.

## Papers, lists and reports

- Report cards, merit list, class register, fees billed.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Printing all report cards of a class at once, fee balances per class, a page for parents.
- No marks upload to KNEC.

# 17. Healthcare

## What it is for

A clinic or hospital from the front desk to the bill and the claim.

**Module code:** `hms`. **Works together with:** Finance, Inventory.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Reception | Patients, appointments, billing | `reception` |
| Nurse | Vital signs, wards | `nurse` |
| Doctor | Notes, diagnoses, orders | `doctor` |
| Laboratory | Results | `labtech` |
| Pharmacist | Dispenses | `pharmacist` |

## Set up once, in this order

1. **Hospital set-up**: payers (cash, insurers, SHA) with their co-payment, then services with prices, wards and beds.
2. The pharmacy's warehouse and the accounts (System settings).

## Daily work

### A visit

1. Patients: find or register; open a visit with who pays.
2. Queue and triage: the nurse measures.
3. The doctor writes notes, the diagnosis and orders.
4. Laboratory: enter the result; a second person confirms it.
5. Pharmacy: dispense; stock goes down.
6. Billing: check and choose Bill now. The patient's and the payer's parts become two invoices.

### Finance rejected an invoice

1. Billing, open the visit. It says that an invoice was rejected.
2. Open again, correct what was wrong, Bill now. Only the rejected part gets a new invoice.

### Claims

1. Billing, Claims: choose the payer and the month, mark them as sent with a batch number.

## What the system makes sure of

- Notes and vital signs are never changed; a correction is a new entry.
- Reception does not see medical notes.
- A result counts only after a second person confirmed it.
- A payer that asks for a pre-authorisation cannot be billed without its number.

## Papers, lists and reports

- Beds in use, income per department, top diagnoses, claims, use of medicines.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- Sending claims to SHA or insurers electronically, theatre, drug charts on the ward, deposits.
- **The system is not certified by the Digital Health Agency.**

# 18. Bank back-office

## What it is for

For banks and SACCOs: who has access to the core banking system, and its daily totals in the ledger. It is not core banking.

**Module code:** `bnk`. **Works together with:** Finance, HR.

## Who uses it

| Person | Does | Demo user |
|---|---|---|
| Bank operations | Access requests, daily totals | `banking` |
| Manager | Approves | `approver` |

## Set up once, in this order

1. **Mapping**: job to core role, branch to core branch, core account to ledger account.

## Daily work

### Access for a colleague

1. Core banking access: compare with HR; people without a job but with access are shown.
2. Ask for access. Another person approves; it is sent to the core system.

### Daily totals

1. Daily GL totals: import the file of the day.
2. Choose the accounts that are missing.
3. Post the day; one journal is made. Give the import and the post permission to different people: the system does not force that yet.

## What the system makes sure of

- Somebody who left HR shows up as access to be taken away.
- A day is posted once, and only when it balances.

## Papers, lists and reports

- Access list, differences with HR, days posted and missing.
- Every list and paper can be previewed and downloaded as PDF, Excel or CSV.

## Not there yet

- A live connection to a real core banking system: today a simulator answers.

# Open points

The full list, with numbers, is in the Gap register (`.claude/notes/STATE.md`). Do not promise anything from "Not there yet".
