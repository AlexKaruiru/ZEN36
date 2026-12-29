---
title: ZEN36 - Presentation guide
subtitle: How to show it, what to say and what not to promise
prepared_for: Whoever gives a demo
classification: Internal
version: 1.0
date: 29 December 2026
output_name: ZEN36_Presentation_Guide
---

# 1. The story in one minute

> "In most organisations the shop, the store, the office and payroll each have their own file, and at the end of the month somebody spends days making them agree. In ZEN36 they are the same file. I will show you one thing that is bought, sold and paid, and you will see the books follow by themselves. And I will show you that I cannot approve my own work."

# 2. Before the demo

1. Start the server and the screens; sign in once as `admin`.
2. Choose the **client's colours** under Appearance and enter **their name and logo** under Organisation.
3. Hide the modules they will not buy.
4. Sign in as `accountant` in one browser and as `approver` in another. Changing people is the best part of the demo.
5. Do the whole route once, one hour before.
6. Demo passwords are only for a demo server. Never show them on a system with real data.

# 3. Route A: 20 minutes, for a director

| Min | Stop | Show | Say |
|---|---|---|---|
| 0-2 | Home | What waits for me | "The day starts with what needs me." |
| 2-6 | Procurement | `buyer` makes an order, `approver` approves it, `store` receives a part | "Nobody can receive more than was ordered." |
| 6-9 | Inventory | The balance went up; the reorder list | "Nobody typed that." |
| 9-12 | Point of sale | `cashier` sells two items, pays with two ways, closes the shift | "The system asks for the count first, then shows the difference." |
| 12-15 | Finance | Profit and loss; the journal behind one figure | "Every figure can be opened down to its paper." |
| 15-17 | Approval | As `admin`, enter an invoice and try to approve it yourself | "It refuses. So does the database." |
| 17-20 | Their own trade | One screen of route B | "And this is your part." |

# 4. Route B: 45 minutes, by trade

**School**: admit a student; bill the term; show the invoice in receivables; enter marks as `teacher`; publish; print a report card; show the timetable.

**Hospital**: `reception` opens a visit; `nurse` measures; `doctor` orders a blood count; `labtech` enters the result and `approver` confirms it; `pharmacist` dispenses and stock goes down; bill, and show the two invoices for patient and insurer. Then show that reception cannot see the notes.

**Trader**: quote, order, delivery of a part, invoice, return with credit note, aged receivables.

**Projects**: hours of `member`, approval of `manager`, billing with a preview, profitability report.

**Bank or SACCO**: access compared with HR, somebody who left but still has access, daily totals into the ledger. Begin with: "This is not core banking."

**Payroll, for everybody**: preview of a month, payslip, the lists for KRA, NSSF, SHA and housing levy.

# 5. Questions that come

| Question | Honest answer |
|---|---|
| Is eTIMS connected? | "The queue and the signing step are built and tried against a simulator. The live connection needs KRA's approval, which is done per client." |
| M-Pesa? | "It is noted as a way of paying. Automatic matching is the first integration on our list." |
| Can it send our SHA claims? | "It prepares and tracks them. Sending needs certification by the Digital Health Agency, which we do not have yet." |
| Who uses it now? | "Nobody in production yet. You would be a pilot client, with the price and attention that go with it." |
| Is the payroll right? | "The rates are dated data and are tested. We ask your accountant to check the first month beside your current system." |
| Where is our data? | "On your server or one we rent for you, in a normal PostgreSQL database. It is yours and can be exported." |
| What if the internet is down? | "On your own server the office goes on working. A till that works without any connection is planned." |
| Can we have our own fields? | "Not yet; it is on the plan." |
| How are you different from Odoo? | "Kenyan payroll and tax are inside, two people for every approval, and school, clinic and shop in one ledger. Odoo has more apps and a larger community." |

# 6. Never promise

- A date for eTIMS, SHA or a bank connection: it depends on them.
- Core banking.
- Production, several companies in one system, a mobile app: not there.
- That a figure from research is the law. Say "to be confirmed with your accountant".

# 7. After the demo

Write down the three questions you could not answer and send the answers within two days. Add what they missed to the Gap register.
